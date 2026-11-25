using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PortableKiosk.Core.Models;
using PortableKiosk.Core.Services;
using PortableKioksMVC.Models.Admin;

namespace PortableKioksMVC.Controllers;

public partial class AdminController
{
    [HttpGet]
    public IActionResult CatalogConfig(
        [FromServices] CategoryService categories, [FromServices] SizeService sizes)
    {
        return CatalogPage(categories, sizes);
    }

    [HttpPost]
    public IActionResult AddCategory([Bind(Prefix = "AddCategory")] CategoryInput input,
        [FromServices] CategoryService categories, [FromServices] SizeService sizes)
    {
        return SaveCategory(input, categories, sizes, editing: false);
    }

    [HttpPost]
    public IActionResult UpdateCategory([Bind(Prefix = "UpdateCategory")] CategoryInput input,
        [FromServices] CategoryService categories, [FromServices] SizeService sizes)
    {
        return SaveCategory(input, categories, sizes, editing: true);
    }

    [HttpPost]
    public IActionResult DeleteCategory([Bind(Prefix = "DeleteCategory")] EntityId input,
        [FromServices] CategoryService categories)
    {
        try
        {
            if (input.Id <= 0 || !categories.Delete(input.Id))
                return CatalogAlert("The category no longer exists.", isError: true);

            return CatalogAlert("Category deleted.");
        }
        catch (SqlException exception) when (exception.Number == 547)
        {
            return CatalogAlert("This category still contains products. Move or delete those products first.", isError: true);
        }
    }

    [HttpPost]
    public IActionResult AddSize([Bind(Prefix = "AddSize")] SizeInput input,
        [FromServices] CategoryService categories, [FromServices] SizeService sizes)
    {
        return SaveSize(input, categories, sizes, editing: false);
    }

    [HttpPost]
    public IActionResult UpdateSize([Bind(Prefix = "UpdateSize")] SizeInput input,
        [FromServices] CategoryService categories, [FromServices] SizeService sizes)
    {
        return SaveSize(input, categories, sizes, editing: true);
    }

    [HttpPost]
    public IActionResult DeleteSize([Bind(Prefix = "DeleteSize")] EntityId input,
        [FromServices] SizeService sizes)
    {
        try
        {
            if (input.Id <= 0 || !sizes.Delete(input.Id))
                return CatalogAlert("The size no longer exists.", isError: true);

            return CatalogAlert("Size deleted.");
        }
        catch (SqlException exception) when (exception.Number == 547)
        {
            return CatalogAlert("This size is assigned to product variants. Change or delete those variants first.", isError: true);
        }
    }

    private IActionResult SaveCategory(CategoryInput input, CategoryService categories,
        SizeService sizes, bool editing)
    {
        string modal = editing ? "editCategoryModal" : "addCategoryModal";
        if (!ModelState.IsValid)
            return CatalogPage(categories, sizes, modal, FirstFormError());
        if (editing && input.Id <= 0)
            return CatalogPage(categories, sizes, modal, "The selected category is invalid.");

        var category = new Category
        {
            CategoryID = input.Id,
            CategoryName = input.Name,
            IsAvailable = input.IsAvailable
        };

        try
        {
            if (!editing)
                categories.Add(category);
            else if (!categories.Update(category))
                return CatalogPage(categories, sizes, modal, "The category no longer exists.");
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            return CatalogPage(categories, sizes, modal, "A category with this name already exists.");
        }
        catch (ArgumentException exception)
        {
            return CatalogPage(categories, sizes, modal, exception.Message);
        }

        return CatalogAlert(editing ? "Category updated." : "Category added.");
    }

    private IActionResult SaveSize(SizeInput input, CategoryService categories, SizeService sizes, bool editing)
    {
        string modal = editing ? "editSizeModal" : "addSizeModal";
        if (!ModelState.IsValid)
            return CatalogPage(categories, sizes, modal, FirstFormError());
        if (editing && input.Id <= 0)
            return CatalogPage(categories, sizes, modal, "The selected size is invalid.");

        var size = new Size { SizeID = input.Id, SizeName = input.Name };

        try
        {
            if (!editing)
                sizes.Add(size);
            else if (!sizes.Update(size))
                return CatalogPage(categories, sizes, modal, "The size no longer exists.");
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            return CatalogPage(categories, sizes, modal, "A size with this name already exists.");
        }
        catch (ArgumentException exception)
        {
            return CatalogPage(categories, sizes, modal, exception.Message);
        }

        return CatalogAlert(editing ? "Size updated." : "Size added.");
    }

    private IActionResult CatalogAlert(string message, bool isError = false)
    {
        TempData[isError ? "Error" : "Success"] = message;
        return RedirectToAction(nameof(CatalogConfig));
    }

    private ViewResult CatalogPage(CategoryService categories, SizeService sizes,
        string? modal = null, string? error = null)
    {
        return View(nameof(CatalogConfig), new CatalogConfigPage
        {
            Categories = categories.GetAll(),
            Sizes = sizes.GetAll(),
            OpenModal = modal,
            Error = error
        });
    }

    private string FirstFormError()
    {
        return ModelState.Values.SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage)
            .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
            ?? "Please check the submitted fields.";
    }
}
