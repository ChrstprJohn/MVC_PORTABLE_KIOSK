using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PortableKiosk.Core.Services;
using PortableKioksMVC.Models.ViewModels;

namespace PortableKioksMVC.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StatusController(KitchenBoardService board, ILogger<StatusController> logger) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        try
        {
            return View(new PublicOrderStatusViewModel(board.GetPublicStatusOrders(), null));
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Could not load the public order status");
            return View(new PublicOrderStatusViewModel([], "Order status is unavailable. This page will retry shortly."));
        }
    }
}
