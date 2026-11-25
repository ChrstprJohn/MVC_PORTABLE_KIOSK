using System.Globalization;

namespace PortableKioksMVC.Models.ViewModels;

public static class PosPresentation
{
    private static readonly CultureInfo PhilippineCulture = CultureInfo.GetCultureInfo("en-PH");

    public static string Money(decimal amount) => "₱" + amount.ToString("N2", PhilippineCulture);

    public static string CategoryIcon(string categoryName)
    {
        string normalized = (categoryName ?? string.Empty).Trim().ToLowerInvariant();
        string shape;

        if (normalized.Contains("burger") || normalized.Contains("sandwich"))
        {
            shape = "<path d=\"M4 10a8 8 0 0 1 16 0H4Zm-1 3h18v2H3Zm1 4h16a2 2 0 0 1-2 3H6a2 2 0 0 1-2-3Z\"/><path d=\"M8 13v2m4-2v2m4-2v2\"/>";
        }
        else if (normalized.Contains("chicken") || normalized.Contains("poultry"))
        {
            shape = "<path d=\"M14.5 5.5a4.5 4.5 0 0 0-6.4 6.4l3.9 3.9 6.4-6.4-3.9-3.9Z\"/><path d=\"m12 15.5 2.4 2.4m0 0a2 2 0 1 0 2.8-2.8m-2.8 2.8a2 2 0 1 0-2.8 2.8\"/>";
        }
        else if (normalized.Contains("side") || normalized.Contains("fries") || normalized.Contains("potato"))
        {
            shape = "<path d=\"m7 4 2 8m3-9v9m4-8-1 8M5 13h14l-1.5 7h-11L5 13Z\"/>";
        }
        else if (normalized.Contains("drink") || normalized.Contains("beverage") || normalized.Contains("coffee"))
        {
            shape = "<path d=\"M6 5h12l-1 15H7L6 5Zm3 0 5-3m-7 8h10\"/>";
        }
        else if (normalized.Contains("dessert") || normalized.Contains("sweet") || normalized.Contains("ice cream"))
        {
            shape = "<path d=\"M6 9a6 6 0 0 1 12 0c0 2.5-2 4.5-6 4.5S6 11.5 6 9Zm2 4.5 4 8 4-8M5 9h14\"/>";
        }
        else
        {
            shape = "<rect x=\"4\" y=\"4\" width=\"6\" height=\"6\" rx=\"1\"/><rect x=\"14\" y=\"4\" width=\"6\" height=\"6\" rx=\"1\"/><rect x=\"4\" y=\"14\" width=\"6\" height=\"6\" rx=\"1\"/><rect x=\"14\" y=\"14\" width=\"6\" height=\"6\" rx=\"1\"/>";
        }

        return "<svg aria-hidden=\"true\" viewBox=\"0 0 24 24\" width=\"20\" height=\"20\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\">" + shape + "</svg>";
    }
}
