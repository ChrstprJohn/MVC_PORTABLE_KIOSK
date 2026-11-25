using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;
using PortableKioksMVC.Models.Admin;

namespace PortableKioksMVC.Controllers;

public partial class AdminController
{
    [HttpGet]
    public IActionResult StaffAccounts([FromServices] StaffAccountService staff, int? view, int? edit)
    {
        int? id = view ?? edit;
        if (!id.HasValue)
            return StaffPage(staff);

        var selected = id.Value > 0 ? staff.GetByID(id.Value) : null;
        if (selected is null)
        {
            TempData["Error"] = "The selected staff account could not be found.";
            return RedirectToAction(nameof(StaffAccounts));
        }

        return StaffPage(staff, view.HasValue ? "viewStaffModal" : "editStaffModal", selected: selected);
    }

    [HttpPost]
    public IActionResult CreateStaff([Bind(Prefix = "CreateStaff")] NewStaffInput input,
        [FromServices] StaffAccountService staff)
    {
        const string modal = "addStaffModal";
        if (!ModelState.IsValid)
            return StaffPage(staff, modal, FirstFormError());

        var account = input.ToAccount();
        try
        {
            if (input.Role == "ADMIN")
                staff.AddAdmin(account, input.Password);
            else
                staff.AddCrew(account, input.Password);
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            return StaffPage(staff, modal, "That email address already belongs to a staff account.");
        }
        catch (ArgumentException exception)
        {
            return StaffPage(staff, modal, exception.Message);
        }

        TempData["Success"] = account.DisplayName + " added.";
        return RedirectToAction(nameof(StaffAccounts));
    }

    [HttpPost]
    public IActionResult UpdateStaff([Bind(Prefix = "UpdateStaff")] StaffInput input,
        [FromServices] StaffAccountService staff)
    {
        const string modal = "editStaffModal";
        if (!ModelState.IsValid)
            return StaffPage(staff, modal, FirstFormError());
        if (input.Id <= 0)
            return StaffPage(staff, modal, "The selected staff account could not be found.");

        var account = input.ToAccount();
        try
        {
            if (!staff.Update(account))
                return StaffPage(staff, modal, "The staff account could not be updated.");
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            return StaffPage(staff, modal, "That email address already belongs to a staff account.");
        }
        catch (ArgumentException exception)
        {
            return StaffPage(staff, modal, exception.Message);
        }

        TempData["Success"] = account.DisplayName + " updated.";
        return RedirectToAction(nameof(StaffAccounts));
    }

    private ViewResult StaffPage(StaffAccountService staff, string? modal = null,
        string? error = null, StaffAccount? selected = null)
    {
        return View(nameof(StaffAccounts), new StaffAccountsPage
        {
            Staff = staff.GetAll(),
            SelectedStaff = selected,
            UpdateStaff = selected is null ? new StaffInput() : StaffInput.FromAccount(selected),
            OpenModal = modal,
            Error = error
        });
    }
}
