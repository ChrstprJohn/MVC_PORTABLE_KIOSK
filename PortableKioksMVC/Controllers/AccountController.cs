using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PortableKiosk.Core.Services;
using PortableKiosk.Web;
using PortableKioksMVC.Models;

namespace PortableKioksMVC.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountController(StaffAccountService staffAccounts, ILogger<AccountController> logger) : Controller
{
    [HttpGet]
    public IActionResult Login(string? mode)
    {
        var model = new StaffLoginViewModel { Mode = NormalizeMode(mode) };
        if (model.Mode is not null && User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole("ADMIN") || model.Mode != "admin" && User.IsInRole("CREW"))
                return Workspace(model.Mode);
            model.Message = "This account does not have access to the selected workspace.";
        }
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Login([FromForm] StaffLoginViewModel model)
    {
        model.Message = null;
        model.Mode = NormalizeMode(model.Mode);
        if (model.Mode is null || !ModelState.IsValid)
            return View(model);

        try
        {
            var staff = staffAccounts.Authenticate(model.Email.Trim(), model.Password);
            if (staff is null)
                model.Message = "The email or password is incorrect.";
            else if (model.Mode == "admin" && staff.StaffRole != "ADMIN")
                model.Message = "This account does not have access to the selected workspace.";
            else
            {
                HttpContext.Session.Clear();
                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                    StaffCookieEvents.CreatePrincipal(staff));
                return Workspace(model.Mode);
            }
        }
        catch (SqlException exception)
        {
            logger.LogWarning(exception, "Staff sign-in could not access the MVC database.");
            model.Message = "The login service is currently unavailable.";
        }
        return View(model);
    }

    [HttpPost]
    public new async Task<IActionResult> SignOut()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult Denied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View("Problem", ("Access denied", "This account does not have access to the selected workspace."));
    }

    [Route("/Account/Error")]
    [IgnoreAntiforgeryToken]
    public IActionResult Error()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View("Problem", ("Something went wrong", "Try again or ask a crew member for help."));
    }

    private IActionResult Workspace(string mode) => mode switch
    {
        "admin" => RedirectToAction("CatalogConfig", "Admin"),
        "kitchen" => RedirectToAction("Board", "Kitchen"),
        _ => RedirectToAction("Index", "Pos")
    };

    private static string? NormalizeMode(string? mode) =>
        mode?.ToLowerInvariant() is "admin" or "pos" or "kitchen" ? mode.ToLowerInvariant() : null;
}
