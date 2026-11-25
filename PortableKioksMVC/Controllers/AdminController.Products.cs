using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;
using PortableKioksMVC.Models.Admin;
using PortableKioksMVC.Services;

namespace PortableKioksMVC.Controllers;

public partial class AdminController
{
    [HttpGet]
    public IActionResult Products([FromServices] ProductService products,
        [FromServices] ProductVariantService variants, [FromServices] CategoryService categories,
        [FromServices] SizeService sizes)
    {
        return ProductsPage(products, variants, categories, sizes);
    }

    [HttpPost]
    public IActionResult AddProduct([Bind(Prefix = "AddProduct")] ProductInput input,
        [FromServices] ProductService products, [FromServices] ProductVariantService variants,
        [FromServices] CategoryService categories, [FromServices] SizeService sizes)
    {
        return SaveProduct(input, products, variants, categories, sizes, editing: false);
    }

    [HttpPost]
    public IActionResult UpdateProduct([Bind(Prefix = "UpdateProduct")] ProductInput input,
        [FromServices] ProductService products, [FromServices] ProductVariantService variants,
        [FromServices] CategoryService categories, [FromServices] SizeService sizes)
    {
        return SaveProduct(input, products, variants, categories, sizes, editing: true);
    }

    [HttpPost]
    public IActionResult DeleteProduct([Bind(Prefix = "DeleteProduct")] EntityId input,
        [FromServices] ProductService products, [FromServices] ProductImageStore images)
    {
        if (input.Id <= 0)
            return ProductAlert("The selected product is invalid.", isError: true);
        try
        {
            if (!products.Delete(input.Id, out var deletedImages))
                return ProductAlert("The product no longer exists.", isError: true);

            foreach (var path in deletedImages)
                images.Delete(path);
        }
        catch (SqlException exception) when (exception.Number == 547)
        {
            return ProductAlert("This product has order history. Mark it unavailable instead.", isError: true);
        }

        return ProductAlert("Product deleted.");
    }

    [HttpPost]
    public async Task<IActionResult> AddVariants([Bind(Prefix = "AddVariants")] AddVariantsInput input,
        [FromServices] ProductService products, [FromServices] ProductVariantService variants,
        [FromServices] CategoryService categories, [FromServices] SizeService sizes,
        [FromServices] ProductImageStore images, CancellationToken cancellationToken)
    {
        const string modal = "addVariantModal";
        IActionResult Error(string message) => ProductsPage(products, variants, categories, sizes, modal, message, input);

        if (!ModelState.IsValid)
            return Error(FirstFormError());
        if (input.ProductId <= 0 || products.GetByID(input.ProductId) is null)
            return Error("The selected product no longer exists.");

        var rows = input.Rows.Where(row => !row.IsBlank).ToArray();
        if (rows.Length == 0)
            return Error("Select at least one variant to save.");

        var availableSizes = sizes.GetAll().Select(size => size.SizeID).ToHashSet();
        if (rows.Length > availableSizes.Count + 1)
            return Error("Choose a different size for each variant.");

        var newVariants = new List<ProductVariant>();
        var chosenSizes = new HashSet<int?>();
        foreach (var row in rows)
        {
            if (!TryGetVariantSize(row.SizeKey, availableSizes, out int? sizeId))
                return Error("Choose a valid size or serving for each variant.");
            if (!chosenSizes.Add(sizeId))
                return Error("Each size can only be selected once.");
            if (!TryGetVariantPrice(row.Price, out decimal price))
                return Error("Enter a price from 0 to 99,999,999.99 with up to two decimal places for each variant.");

            newVariants.Add(new ProductVariant
            {
                ProductID = input.ProductId,
                SizeID = sizeId,
                Price = price,
                IsAvailable = input.IsAvailable
            });
        }

        bool committed = false;
        string? error = null;
        try
        {
            for (int i = 0; i < rows.Length; i++)
                newVariants[i].ImagePath = await images.SaveAsync(rows[i].Image, cancellationToken);

            variants.AddRange(newVariants);
            committed = true;
        }
        catch (ArgumentException exception)
        {
            error = exception.Message;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627 or 547)
        {
            error = "One or more selected sizes are no longer available for this product.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = "The variant images could not be saved. Try uploading them again.";
        }
        finally
        {
            if (!committed)
                foreach (var variant in newVariants)
                    images.Delete(variant.ImagePath);
        }

        return error is null ? ProductAlert("Variants added successfully.") : Error(error);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateVariant([Bind(Prefix = "UpdateVariant")] UpdateVariantInput input,
        [FromServices] ProductService products, [FromServices] ProductVariantService variants,
        [FromServices] CategoryService categories, [FromServices] SizeService sizes,
        [FromServices] ProductImageStore images, CancellationToken cancellationToken)
    {
        var existing = input.Id > 0 ? variants.GetByID(input.Id) : null;
        IActionResult Error(string message) => ProductsPage(products, variants, categories, sizes,
            "editVariantModal", message, selectedVariant: existing);

        if (!ModelState.IsValid)
            return Error(FirstFormError());
        if (existing is null)
            return Error("The selected variant no longer exists.");
        if (!TryGetVariantSize(input.SizeKey, sizes.GetAll().Select(size => size.SizeID).ToHashSet(), out int? sizeId))
            return Error("Choose a valid size or serving.");
        if (!TryGetVariantPrice(input.Price, out decimal price))
            return Error("Enter a price from 0 to 99,999,999.99 with up to two decimal places.");

        string? newImage = null;
        string? previousImage = null;
        bool committed = false;
        string? error = null;
        try
        {
            newImage = await images.SaveAsync(input.Image, cancellationToken);
            committed = variants.Update(new ProductVariant
            {
                ProductVariantID = existing.ProductVariantID,
                ProductID = existing.ProductID,
                ImagePath = newImage,
                SizeID = sizeId,
                Price = price,
                IsAvailable = input.IsAvailable
            }, out previousImage);
            if (!committed)
                error = "The variant no longer exists.";
        }
        catch (ArgumentException exception)
        {
            error = exception.Message;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627 or 547)
        {
            error = "The selected size is no longer available for this product.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = "The variant image could not be saved. Try uploading it again.";
        }
        finally
        {
            if (!committed)
                images.Delete(newImage);
        }

        if (error is not null)
            return Error(error);
        if (newImage is not null)
            images.Delete(previousImage);

        return ProductAlert("Variant updated successfully.");
    }

    [HttpPost]
    public IActionResult DeleteVariant([Bind(Prefix = "DeleteVariant")] EntityId input,
        [FromServices] ProductVariantService variants, [FromServices] ProductImageStore images)
    {
        if (input.Id <= 0)
            return ProductAlert("The selected variant is invalid.", isError: true);
        try
        {
            if (!variants.Delete(input.Id, out var deletedImage))
                return ProductAlert("The variant no longer exists.", isError: true);

            images.Delete(deletedImage);
        }
        catch (SqlException exception) when (exception.Number == 547)
        {
            return ProductAlert("This variant is used in an order. Mark it unavailable instead.", isError: true);
        }

        return ProductAlert("Variant deleted successfully.");
    }

    private IActionResult SaveProduct(ProductInput input, ProductService products, ProductVariantService variants,
        CategoryService categories, SizeService sizes, bool editing)
    {
        string modal = editing ? "editProductModal" : "addProductModal";
        IActionResult Error(string message) => ProductsPage(products, variants, categories, sizes, modal, message);

        if (!ModelState.IsValid)
            return Error(FirstFormError());
        if (editing && input.Id <= 0)
            return Error("The selected product is invalid.");

        var product = new Product
        {
            ProductID = input.Id,
            CategoryID = input.CategoryId,
            ProductName = input.Name,
            ProductDescription = editing ? input.Description : null,
            IsAvailable = input.IsAvailable
        };

        try
        {
            if (!editing)
                products.Add(product);
            else if (!products.Update(product))
                return Error("The product no longer exists.");
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            return Error("A product with this name already exists in the selected category.");
        }
        catch (SqlException exception) when (exception.Number == 547)
        {
            return Error("The selected category no longer exists.");
        }
        catch (ArgumentException exception)
        {
            return Error(exception.Message);
        }

        return ProductAlert(editing ? "Product updated." : "Product added.");
    }

    private IActionResult ProductAlert(string message, bool isError = false)
    {
        TempData[isError ? "Error" : "Success"] = message;
        return RedirectToAction(nameof(Products));
    }

    private ViewResult ProductsPage(ProductService products, ProductVariantService variants,
        CategoryService categories, SizeService sizes, string? modal = null, string? error = null,
        AddVariantsInput? addVariants = null, ProductVariant? selectedVariant = null)
    {
        var sizesList = sizes.GetAll();
        var variantLookup = variants.GetAll().ToLookup(variant => variant.ProductID);
        var groups = products.GetAll()
            .GroupBy(product => new { product.CategoryID, product.CategoryName })
            .OrderBy(group => group.Key.CategoryName, StringComparer.CurrentCultureIgnoreCase)
            .Select(group => new ProductCategoryGroup(group.Key.CategoryID, group.Key.CategoryName,
                group.Select(product => new ProductCard(product, variantLookup[product.ProductID].ToList())).ToList()))
            .ToList();
        var activeCard = groups.SelectMany(group => group.Products)
            .FirstOrDefault(card => card.Product.ProductID == addVariants?.ProductId);

        var bulkInput = addVariants ?? new AddVariantsInput { IsAvailable = true };
        int rowCount = sizesList.Count + 1;
        if (bulkInput.Rows.Count > rowCount)
            bulkInput.Rows.RemoveRange(rowCount, bulkInput.Rows.Count - rowCount);
        while (bulkInput.Rows.Count < rowCount)
            bulkInput.Rows.Add(new VariantInput());

        List<SelectListItem> sizeOptions = [new("Standard / No size", "NONE")];
        sizeOptions.AddRange(sizesList.Select(size => new SelectListItem(size.SizeName, size.SizeID.ToString())));

        return View(nameof(Products), new ProductsPage
        {
            Groups = groups,
            CategoryOptions = categories.GetAll().Select(category => new SelectListItem(category.CategoryName, category.CategoryID.ToString())).ToList(),
            SizeOptions = sizeOptions,
            AddVariants = bulkInput,
            OpenModal = modal,
            Error = error,
            VariantProductName = activeCard?.Product.ProductName,
            VariantSizeKeys = activeCard?.ExistingSizeKeys,
            EditVariantTitle = selectedVariant is null ? null : selectedVariant.ProductName + " — " +
                (selectedVariant.SizeID.HasValue ? selectedVariant.SizeName : "Standard / No size"),
            EditVariantImagePath = selectedVariant?.ImagePath
        });
    }

    private static bool TryGetVariantSize(string? key, HashSet<int> sizes, out int? id)
    {
        id = null;
        if (key == "NONE")
            return true;
        if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) || !sizes.Contains(parsed))
            return false;

        id = parsed;
        return true;
    }

    private static bool TryGetVariantPrice(string? input, out decimal price)
    {
        return decimal.TryParse(input, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out price)
            && price is >= 0 and <= 99999999.99m
            && decimal.Round(price, 2) == price;
    }
}
