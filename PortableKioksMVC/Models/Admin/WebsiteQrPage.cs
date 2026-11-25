namespace PortableKioksMVC.Models.Admin;

public sealed record WebsiteQrPage(string WebsiteUrl, string? SavedUrl, string? Message, bool IsError = false);
