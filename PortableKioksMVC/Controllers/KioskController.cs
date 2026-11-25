using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;
using PortableKiosk.Shared.Constants;
using PortableKiosk.Web;
using PortableKioksMVC.Models.ViewModels;

namespace PortableKioksMVC.Controllers;

[Route("Kiosk/[action]")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class KioskController(
    KioskSettingsService settings,
    CategoryService categories,
    ProductService products,
    ProductVariantService variants,
    CartService cartService,
    OrderService orders,
    PaymentService payments,
    OrderItemService orderItems,
    IOptions<SessionOptions> sessionOptions,
    ILogger<KioskController> logger) : Controller
{
    private const string StateKey = "KioskOrder";
    private static readonly SemaphoreSlim[] SessionLocks = Enumerable.Range(0, 64)
        .Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private ISession Session => HttpContext.Session;
    private KioskOrderState? State => Session.GetJson<KioskOrderState>(StateKey);

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!HttpMethods.IsPost(Request.Method))
        {
            await next();
            return;
        }

        // ASP.NET Core sessions use last-write-wins. Serialize writes for a kiosk cookie
        // and commit before unlocking so a double submit cannot place the order twice.
        var cookie = Request.Cookies[sessionOptions.Value.Cookie.Name!] ?? string.Empty;
        var gate = SessionLocks[StringComparer.Ordinal.GetHashCode(cookie) & (SessionLocks.Length - 1)];
        await gate.WaitAsync(HttpContext.RequestAborted);
        try
        {
            await Session.LoadAsync(HttpContext.RequestAborted);
            await next();
            await Session.CommitAsync(CancellationToken.None);
        }
        finally
        {
            gate.Release();
        }
    }

    [HttpGet("/", Name = "KioskWelcome")]
    [HttpGet]
    public IActionResult Index() => View(settings.Get().IsAvailable);

    [HttpPost]
    public IActionResult Start()
    {
        if (!settings.Get().IsAvailable)
            return RedirectToRoute("KioskWelcome");

        Save(new KioskOrderState());
        return RedirectToAction(nameof(OrderType));
    }

    [HttpGet]
    public IActionResult OrderType()
    {
        var state = State;
        return BeforePayment(state, requireOrderType: false) ?? View();
    }

    [HttpPost]
    public IActionResult OrderType(string orderType)
    {
        var state = State;
        if (BeforePayment(state, requireOrderType: false) is { } redirect)
            return redirect;

        if (orderType is not ("DINE_IN" or "TAKEOUT"))
            return BadRequest();

        state!.OrderType = orderType;
        Save(state);
        return RedirectToAction(nameof(Menu));
    }

    [HttpGet]
    public IActionResult Menu(int categoryId = 0, int? productId = null)
    {
        var state = State;
        if (BeforePayment(state) is { } redirect)
            return redirect;

        return ShowMenu(state!, categoryId, productId);
    }

    [HttpPost]
    public IActionResult AddToCart(int categoryId, int productId, int? variantId, int? quantity)
    {
        var state = State;
        if (BeforePayment(state) is { } redirect)
            return redirect;

        if (!variantId.HasValue || !quantity.HasValue)
            return ShowMenu(state!, categoryId, productId, "Choose a size and enter a valid quantity.", variantId, quantity);

        if (!variants.GetAvailableByProductID(productId).Any(item => item.ProductVariantID == variantId.Value))
            return ShowMenu(state!, categoryId, productId, "That product option is no longer available.", variantId, quantity);

        try
        {
            cartService.AddItem(state!.Cart, variantId.Value, quantity.Value);
            Save(state);
            var item = state.Cart.Items.First(item => item.ProductVariantID == variantId.Value);
            TempData["KioskCartAdded"] = $"{item.ProductName} ({item.DisplaySize}) × {quantity} was added successfully.";
            return RedirectToAction(nameof(Menu), new { categoryId });
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return ShowMenu(state!, categoryId, productId, exception.Message, variantId, quantity);
        }
    }

    [HttpGet]
    public IActionResult Cart()
    {
        var state = State;
        return BeforePayment(state) ?? View(new KioskCartViewModel(state!.Cart, TempData["KioskCartError"] as string));
    }

    [HttpPost]
    public IActionResult UpdateCart(int variantId, string operation)
    {
        var state = State;
        if (BeforePayment(state) is { } redirect)
            return redirect;

        var cart = state!.Cart;
        var item = cart.Items.Find(item => item.ProductVariantID == variantId);
        if (item is null)
            return RedirectToAction(nameof(Cart));

        try
        {
            switch (operation)
            {
                case "remove":
                case "decrease" when item.Quantity == 1:
                    cartService.RemoveItem(cart, variantId);
                    break;
                case "decrease":
                    cartService.UpdateQuantity(cart, variantId, item.Quantity - 1);
                    break;
                case "increase" when item.Quantity < 99:
                    cartService.UpdateQuantity(cart, variantId, item.Quantity + 1);
                    break;
                case "increase":
                    break;
                default:
                    return BadRequest();
            }
            Save(state);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            TempData["KioskCartError"] = exception.Message;
        }
        return RedirectToAction(nameof(Cart));
    }

    [HttpGet]
    public IActionResult Payment()
    {
        var state = State;
        return BeforePayment(state, requireCart: true) ?? View();
    }

    [HttpPost]
    public IActionResult Payment(string paymentMethod)
    {
        var state = State;
        if (BeforePayment(state, requireCart: true) is { } redirect)
            return redirect;

        if (paymentMethod is not ("CASHLESS" or "CASH_COUNTER"))
            return BadRequest();

        state!.PaymentMethod = paymentMethod;
        state.FulfillmentMethod = null;
        Save(state);
        return RedirectToAction(paymentMethod == "CASHLESS" ? nameof(OnlinePayment) : nameof(Fulfillment));
    }

    [HttpGet]
    public IActionResult OnlinePayment()
    {
        var state = State;
        return BeforeOnlineConfirmation(state) ?? View(state!.Cart.TotalAmount);
    }

    [HttpPost]
    public IActionResult ConfirmOnlinePayment()
    {
        var state = State;
        if (BeforeOnlineConfirmation(state) is { } redirect)
            return redirect;

        state!.OnlinePaymentConfirmed = true;
        Save(state);
        return RedirectToAction(nameof(Fulfillment));
    }

    [HttpGet]
    public IActionResult Fulfillment()
    {
        var state = State;
        return BeforeFulfillment(state) ?? View(new KioskFulfillmentViewModel(!state!.OnlinePaymentConfirmed));
    }

    [HttpPost]
    public IActionResult Fulfillment(string fulfillmentMethod)
    {
        var state = State;
        if (BeforeFulfillment(state) is { } redirect)
            return redirect;

        if (fulfillmentMethod is not ("TABLE_SERVICE" or "COUNTER_PICKUP"))
            return BadRequest();

        state!.FulfillmentMethod = fulfillmentMethod;
        Save(state);
        return fulfillmentMethod == "TABLE_SERVICE"
            ? RedirectToAction(nameof(TableNumber))
            : PlaceOrder(state, nameof(Fulfillment), null);
    }

    [HttpGet]
    public IActionResult TableNumber()
    {
        var state = State;
        return BeforeTableNumber(state) ?? View(new KioskFulfillmentViewModel(!state!.OnlinePaymentConfirmed));
    }

    [HttpPost]
    public IActionResult TableNumber(string? tableNumber)
    {
        var state = State;
        if (BeforeTableNumber(state) is { } redirect)
            return redirect;

        tableNumber = tableNumber?.Trim();
        if (tableNumber is null || tableNumber.Length is < 1 or > 20 || !tableNumber.All(char.IsAsciiDigit))
            return View(new KioskFulfillmentViewModel(!state!.OnlinePaymentConfirmed, "Enter the number printed on your locator.", tableNumber));

        return PlaceOrder(state!, nameof(TableNumber), tableNumber);
    }

    [HttpGet]
    public IActionResult Complete()
    {
        var state = State;
        if (state is null)
            return RedirectToRoute("KioskWelcome");

        if (state.CompletedOrderId is not int orderId)
            return RedirectToAction(nameof(Fulfillment));

        var order = orders.GetByID(orderId);
        if (order is null)
            return NotFound();

        var payment = payments.GetByOrderID(orderId);
        var items = orderItems.GetByOrderID(orderId).GroupBy(item => item.ProductName)
            .Select(group => new KioskReceiptItem(group.Key, group.Sum(item => item.Quantity))).ToArray();
        var type = order.OrderType == "TAKEOUT" ? "Takeout" : "Dine in";
        var fulfillment = order.FulfillmentMethod == "TABLE_SERVICE" ? "Table service" : "Counter pickup";
        var cashAtCounter = state.PaymentMethod == "CASH_COUNTER";
        var instruction = cashAtCounter ? "Please go to the counter to pay for your order." : "Please wait while we prepare your order.";
        long? remaining = null;
        if (payment?.PaymentMethod == "CASH_COUNTER" && payment.PaymentStatus is "PENDING" or "EXPIRED")
        {
            var expiresAt = DateTime.SpecifyKind(order.ExpiresAt ?? order.CreatedAt.AddMinutes(OrderSettings.LegacyPendingPaymentExpiryMinutes), DateTimeKind.Utc);
            remaining = payment.PaymentStatus == "EXPIRED" ? 0 : Math.Max(0, (long)(expiresAt - DateTime.UtcNow).TotalMilliseconds);
        }

        return View(new KioskReceiptViewModel(order.OrderNumber, type, fulfillment, instruction, items, remaining));
    }

    [HttpPost]
    public IActionResult Finish()
    {
        if (State?.CompletedOrderId is not null)
            Session.Remove(StateKey);

        return RedirectToRoute("KioskWelcome");
    }

    [HttpPost]
    public IActionResult Cancel()
    {
        var state = State;
        if (state?.OnlinePaymentConfirmed == true)
            return RedirectToAction(state.CompletedOrderId.HasValue ? nameof(Complete) : nameof(Fulfillment));

        Session.Remove(StateKey);
        return RedirectToRoute("KioskWelcome");
    }

    private void Save(KioskOrderState state) => Session.SetJson(StateKey, state);

    private IActionResult? BeforePayment(KioskOrderState? state, bool requireOrderType = true, bool requireCart = false)
    {
        if (state is null) return RedirectToRoute("KioskWelcome");
        if (state.CompletedOrderId.HasValue) return RedirectToAction(nameof(Complete));
        if (state.OnlinePaymentConfirmed) return RedirectToAction(nameof(Fulfillment));
        if (requireOrderType && state.OrderType is null) return RedirectToAction(nameof(OrderType));
        if (requireCart && state.Cart.IsEmpty) return RedirectToAction(nameof(Cart));
        return null;
    }

    private IActionResult? BeforeOnlineConfirmation(KioskOrderState? state) =>
        BeforePayment(state, requireCart: true) ?? (state!.PaymentMethod == "CASHLESS" ? null : RedirectToAction(nameof(Payment)));

    private IActionResult? BeforeFulfillment(KioskOrderState? state)
    {
        if (state is null) return RedirectToRoute("KioskWelcome");
        if (state.CompletedOrderId.HasValue) return RedirectToAction(nameof(Complete));
        if (state.OrderType is null) return RedirectToAction(nameof(OrderType));
        if (state.Cart.IsEmpty) return RedirectToAction(nameof(Cart));
        return state.PaymentMethod switch
        {
            "CASH_COUNTER" => null,
            "CASHLESS" when state.OnlinePaymentConfirmed => null,
            "CASHLESS" => RedirectToAction(nameof(OnlinePayment)),
            _ => RedirectToAction(nameof(Payment))
        };
    }

    private IActionResult? BeforeTableNumber(KioskOrderState? state) =>
        BeforeFulfillment(state) ?? (state!.FulfillmentMethod == "TABLE_SERVICE" ? null : RedirectToAction(nameof(Fulfillment)));

    private IActionResult PlaceOrder(KioskOrderState state, string view, string? tableNumber)
    {
        try
        {
            var order = orders.PlaceOrder(state.Cart, state.OrderType!, state.PaymentMethod!, state.FulfillmentMethod!, tableNumber!);
            state.CompletedOrderId = order.OrderID;
            state.Cart.Items.Clear();
            Save(state);
            return RedirectToAction(nameof(Complete));
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return View(view, new KioskFulfillmentViewModel(!state.OnlinePaymentConfirmed, exception.Message, tableNumber));
        }
        catch (Microsoft.Data.SqlClient.SqlException exception)
        {
            logger.LogError(exception, "Could not place kiosk order.");
            return View(view, new KioskFulfillmentViewModel(!state.OnlinePaymentConfirmed, "Your order could not be saved. Please try again.", tableNumber));
        }
    }

    private IActionResult ShowMenu(KioskOrderState state, int categoryId, int? productId, string? error = null, int? variantId = null, int? quantity = null)
    {
        var menuCategories = categories.GetAvailable();
        var category = menuCategories.Find(item => item.CategoryID == categoryId);
        Product? product = productId.HasValue ? products.GetAvailableByID(productId.Value) : null;
        List<ProductVariant> options = product is null ? [] : variants.GetAvailableByProductID(product.ProductID);
        if (productId.HasValue && options.Count == 0)
        {
            product = null;
            error = "That product is no longer available.";
        }

        IReadOnlyList<KioskMenuItem> menuItems = product is null
            ? BuildMenuItems(categoryId > 0 ? products.GetAvailableByCategoryID(categoryId) : products.GetTopSellingAvailable(5))
            : [];

        ViewData["KioskCart"] = state.Cart;
        return View(nameof(Menu), new KioskMenuViewModel(menuCategories, categoryId, category?.CategoryName, menuItems,
            product, options, options.Any(item => item.ProductVariantID == variantId) ? variantId : options.FirstOrDefault()?.ProductVariantID,
            quantity is > 0 and <= 99 ? quantity.Value : 1, error, TempData["KioskCartAdded"] as string));
    }

    private List<KioskMenuItem> BuildMenuItems(IEnumerable<Product> menuProducts)
    {
        var result = new List<KioskMenuItem>();
        foreach (var product in menuProducts)
        {
            var options = variants.GetAvailableByProductID(product.ProductID);
            if (options.Count > 0)
                result.Add(new KioskMenuItem(product.ProductID, product.ProductName, options.Find(option => !string.IsNullOrWhiteSpace(option.ImagePath))?.ImagePath));
        }
        return result;
    }
}
