using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using PortableKiosk.Core.Models;

namespace PortableKioksMVC.Models.Admin;

public sealed class ProductsPage
{
    public required IReadOnlyList<ProductCategoryGroup> Groups { get; init; }
    public required IReadOnlyList<SelectListItem> CategoryOptions { get; init; }
    public required IReadOnlyList<SelectListItem> SizeOptions { get; init; }
    public ProductInput AddProduct { get; } = new() { IsAvailable = true };
    public ProductInput UpdateProduct { get; } = new();
    public EntityId DeleteProduct { get; } = new();
    public required AddVariantsInput AddVariants { get; init; }
    public UpdateVariantInput UpdateVariant { get; } = new();
    public EntityId DeleteVariant { get; } = new();
    public string? OpenModal { get; init; }
    public string? Error { get; init; }
    public string? VariantProductName { get; init; }
    public string? VariantSizeKeys { get; init; }
    public string? EditVariantTitle { get; init; }
    public string? EditVariantImagePath { get; init; }
}

public sealed record ProductCategoryGroup(int CategoryId, string CategoryName, IReadOnlyList<ProductCard> Products);

public sealed record ProductCard(Product Product, IReadOnlyList<ProductVariant> Variants)
{
    public string ExistingSizeKeys => string.Join(",", Variants.Select(variant => variant.SizeID?.ToString() ?? "NONE"));
}

public sealed class ProductInput
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choose a category.")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Product name is required.")]
    [StringLength(100, ErrorMessage = "Product name cannot exceed 100 characters.")]
    public string Name { get; set; } = "";

    [StringLength(500, ErrorMessage = "Description cannot exceed 500 characters.")]
    public string? Description { get; set; }

    public bool IsAvailable { get; set; }
}

public sealed class AddVariantsInput
{
    public int ProductId { get; set; }
    public bool IsAvailable { get; set; }
    public List<VariantInput> Rows { get; set; } = [];
}

public class VariantInput
{
    public string? SizeKey { get; set; }
    public string? Price { get; set; }
    public IFormFile? Image { get; set; }
    public bool IsBlank => string.IsNullOrWhiteSpace(SizeKey) && string.IsNullOrWhiteSpace(Price) && Image is null;
}

public sealed class UpdateVariantInput : VariantInput
{
    public int Id { get; set; }
    public bool IsAvailable { get; set; }
}
