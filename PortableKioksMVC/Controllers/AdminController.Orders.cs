using Microsoft.AspNetCore.Mvc;
using PortableKioksMVC.Models.Admin;
using PortableKioksMVC.Services;

namespace PortableKioksMVC.Controllers;

public partial class AdminController
{
    [HttpGet]
    public IActionResult Orders([FromServices] OrderHistoryService history, [FromQuery] OrderFilters filters,
        int pageNumber = 1, int? orderId = null)
    {
        var page = history.Get(filters, pageNumber, orderId);
        if (orderId.HasValue && page.Detail is null)
            TempData["Error"] = "The selected order could not be found.";
        return View(page);
    }
}
