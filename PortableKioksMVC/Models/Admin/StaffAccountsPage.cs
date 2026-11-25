using System.ComponentModel.DataAnnotations;
using PortableKiosk.Core.Models;

namespace PortableKioksMVC.Models.Admin;

public sealed class StaffAccountsPage
{
    public required IReadOnlyList<StaffAccount> Staff { get; init; }
    public StaffAccount? SelectedStaff { get; init; }
    public NewStaffInput CreateStaff { get; } = new() { Role = "CREW", IsActive = true };
    public StaffInput UpdateStaff { get; init; } = new();
    public string? OpenModal { get; init; }
    public string? Error { get; init; }
}

public class StaffInput
{
    public int Id { get; set; }

    [Required(ErrorMessage = "First name is required.")]
    [StringLength(50, ErrorMessage = "First name cannot exceed 50 characters.")]
    public string FirstName { get; set; } = "";

    [StringLength(50, ErrorMessage = "Middle name cannot exceed 50 characters.")]
    public string? MiddleName { get; set; }

    [Required(ErrorMessage = "Last name is required.")]
    [StringLength(50, ErrorMessage = "Last name cannot exceed 50 characters.")]
    public string LastName { get; set; } = "";

    [StringLength(20, ErrorMessage = "Suffix cannot exceed 20 characters.")]
    public string? Suffix { get; set; }

    [Required(ErrorMessage = "Email address is required.")]
    [StringLength(256, ErrorMessage = "Email address cannot exceed 256 characters.")]
    [RegularExpression(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Role is required.")]
    [RegularExpression("CREW|ADMIN", ErrorMessage = "Choose a valid staff role.")]
    public string Role { get; set; } = "";

    public bool IsActive { get; set; }

    public StaffAccount ToAccount() => new()
    {
        StaffAccountID = Id,
        FirstName = FirstName,
        MiddleName = MiddleName ?? "",
        LastName = LastName,
        Suffix = Suffix ?? "",
        Email = Email,
        StaffRole = Role,
        IsActive = IsActive
    };

    public static StaffInput FromAccount(StaffAccount account) => new()
    {
        Id = account.StaffAccountID,
        FirstName = account.FirstName,
        MiddleName = account.MiddleName,
        LastName = account.LastName,
        Suffix = account.Suffix,
        Email = account.Email,
        Role = account.StaffRole,
        IsActive = account.IsActive
    };
}

public sealed class NewStaffInput : StaffInput
{
    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must contain between 8 and 100 characters.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Confirm the password.")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}
