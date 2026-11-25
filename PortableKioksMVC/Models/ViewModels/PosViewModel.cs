using PortableKiosk.Core.Models;

namespace PortableKioksMVC.Models.ViewModels;

public sealed record PosViewModel(
    PosRegisterState Register,
    PosCatalogGroup? Catalog,
    string Category,
    string ProfileName,
    string? OrderNumber,
    string? Tendered,
    string? Error);

public sealed record PosCommand(
    string? Command, int VariantId, string? LineAction,
    string? Category, string? OrderNumber, string? Tendered);
