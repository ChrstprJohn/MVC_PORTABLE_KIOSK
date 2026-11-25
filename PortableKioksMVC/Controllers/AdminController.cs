using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;
using PortableKioksMVC.Models.Admin;

namespace PortableKioksMVC.Controllers;

[Authorize(Roles = "ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public partial class AdminController : Controller
{
    [HttpGet]
    public IActionResult Settings([FromServices] KioskSettingsService settings)
    {
        var current = settings.Get();
        return View(new SettingsPage(current.IsAvailable, current.PendingPaymentExpiryMinutes));
    }

    [HttpPost]
    public IActionResult Settings([FromServices] KioskSettingsService settings, [FromForm] SettingsPage input)
    {
        if (!ModelState.IsValid || input.PendingPaymentExpiryMinutes is < 1 or > 1440)
            return View(input with { Message = "Enter an expiration from 1 to 1440 minutes." });

        try
        {
            settings.Save(new KioskSettings
            {
                IsAvailable = input.IsAvailable,
                PendingPaymentExpiryMinutes = input.PendingPaymentExpiryMinutes
            });
            TempData["Success"] = "Kiosk settings saved.";
            return RedirectToAction(nameof(Settings));
        }
        catch (SqlException)
        {
            return View(input with { Message = "Settings could not be saved. Try again." });
        }
    }

    [HttpGet]
    public IActionResult WebsiteQr([FromServices] WebsiteQrCodeService service)
    {
        var saved = service.Get()?.WebsiteUrl;
        string welcome = $"{Request.Scheme}://{Request.Host}{Request.PathBase}/";
        return View(new WebsiteQrPage(saved ?? welcome, saved, TempData["QrMessage"] as string));
    }

    [HttpPost]
    public IActionResult WebsiteQr([FromServices] WebsiteQrCodeService service, [FromForm] string? websiteUrl)
    {
        try
        {
            service.Save(websiteUrl ?? "");
            TempData["QrMessage"] = "Link saved. QR code ready to print.";
            return RedirectToAction(nameof(WebsiteQr));
        }
        catch (ArgumentException exception)
        {
            return View(new WebsiteQrPage(websiteUrl ?? "", service.Get()?.WebsiteUrl, exception.Message, true));
        }
        catch (SqlException)
        {
            return View(new WebsiteQrPage(websiteUrl ?? "", null, "The website link could not be saved. Try again.", true));
        }
    }
}
