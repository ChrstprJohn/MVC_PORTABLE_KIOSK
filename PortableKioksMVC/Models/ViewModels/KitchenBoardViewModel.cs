using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;

namespace PortableKioksMVC.Models.ViewModels;

public sealed record KitchenBoardViewModel(
    KitchenCompletedFilter CompletedFilter,
    IReadOnlyList<KitchenOrderCard> Cards,
    string ProfileName,
    string? Error)
{
    public static IReadOnlyList<(string Code, string Label)> Statuses { get; } =
        Array.AsReadOnly(new[]
        {
            ("QUEUED", "Queued"),
            ("PREPARING", "Preparing"),
            ("SERVING", "Serving"),
            ("COMPLETED", "Completed")
        });
}

public sealed record PublicOrderStatusViewModel(
    IReadOnlyList<KitchenOrderCard> Cards,
    string? Error);
