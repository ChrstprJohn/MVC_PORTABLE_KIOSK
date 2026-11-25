using System.ComponentModel.DataAnnotations;
using PortableKiosk.Core.Models;

namespace PortableKioksMVC.Models.Admin;

public sealed class CatalogConfigPage
{
    public required IReadOnlyList<Category> Categories { get; init; }
    public required IReadOnlyList<Size> Sizes { get; init; }
    public CategoryInput AddCategory { get; } = new() { IsAvailable = true };
    public CategoryInput UpdateCategory { get; } = new();
    public SizeInput AddSize { get; } = new();
    public SizeInput UpdateSize { get; } = new();
    public EntityId DeleteCategory { get; } = new();
    public EntityId DeleteSize { get; } = new();
    public string? OpenModal { get; init; }
    public string? Error { get; init; }
}

public sealed class CategoryInput
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Category name is required.")]
    [StringLength(100, ErrorMessage = "Category name cannot exceed 100 characters.")]
    public string Name { get; set; } = "";

    public bool IsAvailable { get; set; }
}

public sealed class SizeInput
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Size name is required.")]
    [StringLength(50, ErrorMessage = "Size name cannot exceed 50 characters.")]
    public string Name { get; set; } = "";
}

public sealed class EntityId
{
    public int Id { get; set; }
}
