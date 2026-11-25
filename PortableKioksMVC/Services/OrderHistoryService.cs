using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;
using PortableKiosk.Shared.Constants;
using PortableKioksMVC.Models.Admin;

namespace PortableKioksMVC.Services;

public sealed class OrderHistoryService(OrderService orders, PaymentService payments, OrderItemService items)
{
    private const int PageSize = 25;

    public OrdersPage Get(OrderFilters filter, int page, int? selectedOrder)
    {
        orders.CancelExpiredPendingOrders();
        var paymentByOrder = payments.GetAll().ToDictionary(payment => payment.OrderID);
        var rows = orders.GetAll().Select(order => BuildRow(order, paymentByOrder.GetValueOrDefault(order.OrderID)))
            .Where(row => Matches(row, filter)).ToList();
        int pageCount = Math.Max(1, (rows.Count + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 1, pageCount);

        OrderHistoryDetail? detail = null;
        if (selectedOrder > 0 && orders.GetByID(selectedOrder.Value) is { } order)
        {
            var row = BuildRow(order, payments.GetByOrderID(order.OrderID));
            detail = new OrderHistoryDetail(row, items.GetByOrderID(order.OrderID));
        }
        return new OrdersPage(filter, rows.Skip((page - 1) * PageSize).Take(PageSize).ToList(),
            rows.Count, page, pageCount, detail);
    }

    private static OrderHistoryRow BuildRow(Order order, Payment? payment)
    {
        var expiresAt = order.ExpiresAt;
        if (payment is { PaymentMethod: "CASH_COUNTER", PaymentStatus: "PENDING" })
        {
            expiresAt ??= order.CreatedAt.AddMinutes(OrderSettings.LegacyPendingPaymentExpiryMinutes);
            if (expiresAt <= DateTime.UtcNow)
                payment.PaymentStatus = "EXPIRED";
        }
        return new OrderHistoryRow(order, payment, expiresAt);
    }

    private static bool Matches(OrderHistoryRow row, OrderFilters filter) =>
        (string.IsNullOrWhiteSpace(filter.Search) ||
            row.Order.OrderNumber.Contains(filter.Search.Trim(), StringComparison.OrdinalIgnoreCase)) &&
        MatchesValue(row.Order.KitchenStatus, filter.KitchenStatus) &&
        MatchesValue(row.Order.OrderType, filter.OrderType) &&
        MatchesValue(row.Order.FulfillmentMethod == "TABLE_SERVICE" ? "TABLE_SERVICE" : "COUNTER_PICKUP", filter.Fulfillment) &&
        MatchesValue(row.Payment?.PaymentStatus, filter.PaymentStatus) &&
        MatchesValue(row.Payment?.PaymentMethod, filter.PaymentMethod);

    private static bool MatchesValue(string? value, string? filter) =>
        string.IsNullOrWhiteSpace(filter) || string.Equals(filter, value, StringComparison.OrdinalIgnoreCase);
}
