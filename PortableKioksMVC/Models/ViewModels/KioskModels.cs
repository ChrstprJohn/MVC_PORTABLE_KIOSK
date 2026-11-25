using System.Globalization;
using PortableKiosk.Core.Models;

namespace PortableKioksMVC.Models.ViewModels;

public sealed class KioskOrderState
{
    public Cart Cart { get; init; } = new();
    public string? OrderType { get; set; }
    public string? PaymentMethod { get; set; }
    public bool OnlinePaymentConfirmed { get; set; }
    public string? FulfillmentMethod { get; set; }
    public int? CompletedOrderId { get; set; }
}

public sealed record KioskMenuItem(int ProductId, string Name, string? ImagePath);

public sealed record KioskMenuViewModel(
    IReadOnlyList<Category> Categories,
    int CategoryId,
    string? CategoryName,
    IReadOnlyList<KioskMenuItem> Products,
    Product? Product,
    IReadOnlyList<ProductVariant> Variants,
    int? SelectedVariantId,
    int Quantity,
    string? Error,
    string? AddedMessage);

public sealed record KioskCartViewModel(Cart Cart, string? Error);

public sealed record KioskFulfillmentViewModel(bool AllowBack, string? Error = null, string? TableNumber = null);

public sealed record KioskReceiptItem(string ProductName, int Quantity);

public sealed record KioskReceiptViewModel(
    string OrderNumber,
    string OrderType,
    string Fulfillment,
    string Instruction,
    IReadOnlyList<KioskReceiptItem> Items,
    long? RemainingMilliseconds);

public static class KioskMoney
{
    public static string Format(decimal value) => "₱" + value.ToString("N2", CultureInfo.GetCultureInfo("en-PH"));
}
