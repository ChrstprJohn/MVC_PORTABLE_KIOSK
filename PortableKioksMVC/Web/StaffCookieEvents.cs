using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;

namespace PortableKiosk.Web;

public sealed class StaffCookieEvents(StaffAccountService staffAccounts) : CookieAuthenticationEvents
{
    internal static ClaimsPrincipal CreatePrincipal(StaffAccount staff) =>
        new(new ClaimsIdentity(
        [
            new(ClaimTypes.NameIdentifier, staff.StaffAccountID.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, staff.DisplayName),
            new(ClaimTypes.Surname, staff.LastName),
            new(ClaimTypes.Email, staff.Email),
            new(ClaimTypes.Role, staff.StaffRole)
        ], CookieAuthenticationDefaults.AuthenticationScheme));

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        if (int.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out int id) &&
            id > 0 && staffAccounts.GetByID(id) is { IsActive: true } staff &&
            staff.StaffRole is "ADMIN" or "CREW")
        {
            var current = context.Principal!;
            if (current.Identity?.Name != staff.DisplayName ||
                current.FindFirstValue(ClaimTypes.Surname) != staff.LastName ||
                current.FindFirstValue(ClaimTypes.Email) != staff.Email ||
                current.FindFirstValue(ClaimTypes.Role) != staff.StaffRole)
            {
                context.ReplacePrincipal(CreatePrincipal(staff));
                context.ShouldRenew = true;
            }
            return;
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        if (IsAnalyticsDetails(context.Request.Path))
            return WriteAnalyticsError(context.Response, StatusCodes.Status401Unauthorized, "Session expired. Sign in again.");

        var mode = context.Request.Path switch
        {
            var path when path.StartsWithSegments("/Admin") => "admin",
            var path when path.StartsWithSegments("/Pos") => "pos",
            var path when path.StartsWithSegments("/Kitchen") => "kitchen",
            _ => null
        };
        context.Response.Redirect(context.Request.PathBase + "/Account/Login" +
            (mode is null ? "" : "?mode=" + mode));
        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context) =>
        IsAnalyticsDetails(context.Request.Path)
            ? WriteAnalyticsError(context.Response, StatusCodes.Status403Forbidden, "This account does not have access to analytics.")
            : base.RedirectToAccessDenied(context);

    private static bool IsAnalyticsDetails(PathString path) =>
        path.Equals("/Admin/AnalyticsDetails", StringComparison.OrdinalIgnoreCase);

    private static Task WriteAnalyticsError(HttpResponse response, int status, string message)
    {
        response.StatusCode = status;
        return response.WriteAsJsonAsync(new Dictionary<string, string> { ["Error"] = message });
    }
}
