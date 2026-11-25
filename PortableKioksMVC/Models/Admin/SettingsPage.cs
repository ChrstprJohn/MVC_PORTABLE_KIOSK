namespace PortableKioksMVC.Models.Admin;

public sealed record SettingsPage(bool IsAvailable, int PendingPaymentExpiryMinutes, string? Message = null);
