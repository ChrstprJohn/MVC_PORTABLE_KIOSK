using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;
using PortableKioksMVC.Models.ViewModels;

namespace PortableKioksMVC.Controllers;

[Authorize(Roles = "ADMIN,CREW")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class KitchenController(
    KitchenBoardService board,
    OrderService orders,
    ILogger<KitchenController> logger) : Controller
{
    [HttpGet]
    public IActionResult Board(string? completed, string? from, string? to)
    {
        var filter = KitchenCompletedFilter.Create(completed, from, to, DateTime.UtcNow);
        IReadOnlyList<KitchenOrderCard> cards = [];
        var error = TempData["KitchenError"] as string;

        try
        {
            cards = board.GetPaidOrders(true, filter);
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Could not load kitchen orders");
            error = "The kitchen board could not load. Refresh to try again.";
        }

        var name = User.FindFirstValue(ClaimTypes.Surname);
        if (string.IsNullOrWhiteSpace(name))
            name = User.Identity?.Name;

        return View(new KitchenBoardViewModel(filter, cards,
            string.IsNullOrWhiteSpace(name) ? "Profile" : name, error));
    }

    [HttpPost]
    public IActionResult UpdateStatus(
        int orderId, string? currentStatus, string? nextStatus,
        string? completed, string? from, string? to)
    {
        if (orderId <= 0 ||
            !KitchenBoardViewModel.Statuses.Any(status => status.Code == currentStatus) ||
            !KitchenBoardViewModel.Statuses.Any(status => status.Code == nextStatus))
        {
            TempData["KitchenError"] = "The order or status could not be identified. Refresh the board.";
        }
        else if (currentStatus != nextStatus)
        {
            try
            {
                if (!orders.SetKitchenStatus(orderId, currentStatus!, nextStatus!))
                    TempData["KitchenError"] = "This order changed or is no longer paid. The board has been refreshed.";
            }
            catch (SqlException exception)
            {
                logger.LogError(exception, "Could not update kitchen order {OrderId}", orderId);
                TempData["KitchenError"] = "The kitchen board could not update this order. Try again.";
            }
        }

        return RedirectToAction(nameof(Board), new { completed, from, to });
    }
}
