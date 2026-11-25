using System.Globalization;
using PortableKiosk.Core.Models;

namespace PortableKioksMVC.Models.Admin;

public sealed record OrderFilters(string? Search, string? PaymentStatus, string? KitchenStatus,
    string? OrderType, string? Fulfillment, string? PaymentMethod)
{
    public Dictionary<string, string> LinkValues(int page, int? orderId = null)
    {
        var values = new Dictionary<string, string> { ["pageNumber"] = page.ToString(CultureInfo.InvariantCulture) };
        foreach (var (key, value) in new[]
        {
            ("search", Search), ("paymentStatus", PaymentStatus), ("kitchenStatus", KitchenStatus),
            ("orderType", OrderType), ("fulfillment", Fulfillment), ("paymentMethod", PaymentMethod)
        })
        {
            if (!string.IsNullOrWhiteSpace(value))
                values[key] = value;
        }
        if (orderId.HasValue)
            values["orderId"] = orderId.Value.ToString(CultureInfo.InvariantCulture);
        return values;
    }
}

public sealed record OrderHistoryRow(Order Order, Payment? Payment, DateTime? ExpiresAt);
public sealed record OrderHistoryDetail(OrderHistoryRow Row, IReadOnlyList<OrderItem> Items);

public sealed record OrdersPage(OrderFilters Filters, IReadOnlyList<OrderHistoryRow> Rows,
    int TotalRows, int PageNumber, int PageCount, OrderHistoryDetail? Detail)
{
    private static readonly CultureInfo PhilippineCulture = CultureInfo.GetCultureInfo("en-PH");
    private static readonly TimeZoneInfo PhilippineTime = TimeZoneInfo.FindSystemTimeZoneById("Asia/Manila");

    public static string FormatDate(DateTime? date) => date is not { } value ? "—" :
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(value, DateTimeKind.Utc), PhilippineTime)
            .ToString("MMM d, yyyy h:mm tt", PhilippineCulture);

    public static string Money(decimal? value) => value is not { } amount ? "—" : amount.ToString("C2", PhilippineCulture);

    public static string Humanize(string? value) => string.IsNullOrWhiteSpace(value) ? "Not recorded" :
        PhilippineCulture.TextInfo.ToTitleCase(value.Replace('_', ' ').ToLowerInvariant());

    public static string Fulfillment(Order order) => order.FulfillmentMethod != "TABLE_SERVICE" ? "Counter pickup" :
        string.IsNullOrWhiteSpace(order.TableNumber) ? "Table service" : $"Table service · {order.TableNumber}";

    public static string PaymentMethod(string? value) => value == "CASH_COUNTER" ? "Cash at counter" : Humanize(value);

    public static string PaymentClass(string? status) => status switch
    {
        "PAID" => "bg-emerald-50 text-emerald-700",
        "PENDING" => "bg-amber-50 text-amber-800",
        "FAILED" or "CANCELLED" or "EXPIRED" => "bg-red-50 text-red-700",
        _ => "bg-slate-100 text-slate-600"
    };

    public static string KitchenClass(string? status) => status switch
    {
        "AWAITING_PAYMENT" => "bg-amber-50 text-amber-800",
        "QUEUED" => "bg-sky-50 text-sky-700",
        "PREPARING" => "bg-blue-50 text-blue-800",
        "SERVING" => "bg-emerald-50 text-emerald-700",
        "COMPLETED" => "bg-slate-100 text-slate-700",
        "CANCELLED" or "EXPIRED" => "bg-red-50 text-red-700",
        _ => "bg-slate-100 text-slate-600"
    };
}
