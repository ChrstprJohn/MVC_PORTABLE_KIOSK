using System.ComponentModel.DataAnnotations;

namespace PortableKioksMVC.Models;

public sealed class StaffLoginViewModel
{
    public string? Mode { get; set; }
    public string? Message { get; set; }
    public string Workspace => Mode switch
    {
        "admin" => "Admin",
        "kitchen" => "Kitchen",
        _ => "POS"
    };

    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Enter your password.")]
    [StringLength(100)]
    public string Password { get; set; } = "";
}
