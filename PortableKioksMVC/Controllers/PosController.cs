using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;
using PortableKiosk.Web;
using PortableKioksMVC.Models.ViewModels;
using PortableKioksMVC.Services;

namespace PortableKioksMVC.Controllers;

[Authorize(Roles = "ADMIN,CREW")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PosController(PosService pos, ILogger<PosController> logger) : Controller
{
    private const string Idle = "IDLE";
    private const string Queue = "QUEUE";
    private const string Register = "REGISTER";
    private const string Choice = "CHOICE";
    private const string Payment = "PAYMENT";
    private const string Cashless = "CASHLESS";
    private const string Receipt = "RECEIPT";

    [HttpGet]
    public IActionResult Index(string? category)
    {
        if (!TryGetStaffId(out var staffId)) return Forbid();
        return ShowRegister(LoadRegister(staffId), category);
    }

    [HttpPost]
    public IActionResult Submit([FromForm] PosCommand input)
    {
        if (!TryGetStaffId(out var staffId)) return Forbid();
        var state = LoadRegister(staffId);
        try
        {
            switch (input.Command)
            {
                case "open-kiosk" when state.Stage == Idle:
                    pos.CancelExpiredPendingOrders();
                    state.Stage = Queue;
                    break;
                case "new-sale" when state.Stage == Idle:
                    state.Sale = pos.StartNewSale();
                    state.Stage = Register;
                    break;
                case "idle" when state.Stage is Queue or Register:
                case "next-sale" when state.Stage == Receipt:
                    state = new PosRegisterState();
                    break;
                case "find-order" when state.Stage == Queue:
                    state.Sale = pos.TakeKioskOrder(input.OrderNumber);
                    state.Stage = Register;
                    break;
                case "add-product" when state.Stage == Register:
                    if (input.VariantId <= 0) throw new ArgumentException("Choose a product from the menu.");
                    pos.AddProduct(state.Sale, input.VariantId, 1);
                    break;
                case "modify-line" when state.Stage == Register:
                    ChangeLine(state.Sale, input);
                    break;
                case "dine-in" when state.Stage == Register && !state.Sale.SourceOrderID.HasValue:
                    state.Sale.OrderType = "DINE_IN";
                    break;
                case "takeout" when state.Stage == Register && !state.Sale.SourceOrderID.HasValue:
                    state.Sale.OrderType = "TAKEOUT";
                    break;
                case "proceed" when state.Stage == Register:
                    if (state.Sale.Cart.IsEmpty) throw new InvalidOperationException("Add at least one product before payment.");
                    state.Stage = Choice;
                    break;
                case "choose-cash" when state.Stage == Choice:
                    state.Stage = Payment;
                    break;
                case "choose-cashless" when state.Stage == Choice:
                    state.Stage = Cashless;
                    break;
                case "back-choice" when state.Stage is Payment or Cashless:
                    state.Stage = Choice;
                    break;
                case "back-sale" when state.Stage == Choice:
                    state.Stage = Register;
                    break;
                case "simulate" when state.Stage == Cashless:
                    CaptureReceipt(state, pos.CompleteMockCashlessSale(state.Sale, staffId), staffId);
                    break;
                case "complete-payment" when state.Stage == Payment:
                    if (!decimal.TryParse(input.Tendered, NumberStyles.Number, CultureInfo.GetCultureInfo("en-PH"), out var cash))
                        throw new ArgumentException("Enter the cash amount received.");
                    CaptureReceipt(state, pos.CompleteCashSale(state.Sale, cash, staffId), staffId);
                    break;
                default:
                    return RedirectToAction(nameof(Index));
            }
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return ShowRegister(state, input.Category, input.OrderNumber, input.Tendered, exception.Message);
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Could not complete POS action {Command}", input.Command);
            var message = input.Command switch
            {
                "open-kiosk" => "Kiosk orders could not be checked. Try again.",
                "find-order" => "This kiosk order could not be opened. Check the number and try again.",
                "add-product" => "That product could not be added. Try again.",
                "simulate" or "complete-payment" => "Payment could not be completed. Check the order and try again.",
                _ => "The register could not complete that action. Try again."
            };
            return ShowRegister(state, input.Category, input.OrderNumber, input.Tendered, message);
        }

        HttpContext.Session.SetJson(SessionKey(staffId), state);
        return RedirectToAction(nameof(Index), new { category = state.Stage == Register ? input.Category : null });
    }

    [HttpGet]
    public IActionResult DownloadReceipt()
    {
        if (!TryGetStaffId(out var staffId)) return Forbid();
        var state = LoadRegister(staffId);
        if (state.Stage != Receipt || state.Receipt is null) return RedirectToAction(nameof(Index));

        var receipt = state.Receipt;
        var number = new string((receipt.Order.OrderNumber ?? "").Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());
        if (number.Length == 0) number = "receipt";
        return File(PosReceiptFormatter.CreateReceiptPdf(receipt), "application/pdf", $"receipt-{number}.pdf");
    }

    private IActionResult ShowRegister(PosRegisterState state, string? category,
        string? orderNumber = null, string? tendered = null, string? error = null)
    {
        PosCatalogGroup? catalog = null;
        if (state.Stage == Register)
        {
            try
            {
                catalog = pos.GetCatalogGroup();
            }
            catch (SqlException exception)
            {
                logger.LogError(exception, "Could not load the POS catalog");
                error ??= "The menu could not be loaded. Refresh the page and try again.";
            }
        }

        var categoryIds = catalog?.CategoryIDs.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList();
        if (category is null || categoryIds?.Contains(category) != true)
            category = categoryIds?.FirstOrDefault() ?? "";

        var profileName = User.FindFirstValue(ClaimTypes.Surname);
        if (string.IsNullOrWhiteSpace(profileName))
            profileName = User.Identity?.Name?.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        return View(nameof(Index), new PosViewModel(state, catalog, category,
            string.IsNullOrWhiteSpace(profileName) ? "Profile" : profileName, orderNumber, tendered, error));
    }

    private void ChangeLine(PosSale sale, PosCommand input)
    {
        if (input.VariantId <= 0) throw new ArgumentException("Choose an item from the receipt.");
        switch (input.LineAction)
        {
            case "increase":
                pos.ChangeQuantity(sale, input.VariantId, 1);
                break;
            case "decrease":
                pos.ChangeQuantity(sale, input.VariantId, -1);
                break;
            case "remove":
                pos.RemoveProduct(sale, input.VariantId);
                break;
            default:
                throw new ArgumentException("Choose a valid item action.");
        }
    }

    private void CaptureReceipt(PosRegisterState state, PosReceipt receipt, int staffId)
    {
        receipt.IssuedByStaffAccountID = staffId;
        var name = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(name)) name = User.FindFirstValue(ClaimTypes.Surname);
        receipt.IssuedByName = string.IsNullOrWhiteSpace(name) ? $"Staff #{staffId}" : name.Trim();
        state.Receipt = receipt;
        state.Sale = null!;
        state.Stage = Receipt;
    }

    private PosRegisterState LoadRegister(int staffId)
    {
        var state = HttpContext.Session.GetJson<PosRegisterState>(SessionKey(staffId)) ?? new PosRegisterState();
        if ((state.Stage is Register or Choice or Payment or Cashless && state.Sale is null) ||
            (state.Stage == Receipt && state.Receipt is null))
            return new PosRegisterState();
        return state;
    }

    private bool TryGetStaffId(out int staffId) =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out staffId) && staffId > 0;

    private static string SessionKey(int staffId) => $"PosRegisterState.{staffId}";
}
