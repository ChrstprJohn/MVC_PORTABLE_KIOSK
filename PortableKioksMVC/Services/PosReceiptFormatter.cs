using System.Globalization;
using System.Text;
using PortableKiosk.Core.Models;

namespace PortableKioksMVC.Services;

public static class PosReceiptFormatter
{
    public static string ReceiptText(PosReceipt receipt) => string.Join("\n", BuildReceiptLines(receipt));

    public static string PaymentPreview(PosSale sale) => string.Join("\n", BuildPaymentReceiptLines(sale)) + "\n";

    public static byte[] CreateReceiptPdf(PosReceipt receipt)
    {
        List<string> lines = BuildReceiptLines(receipt);
        const int lineHeight = 12;
        int height = 40 + lines.Count * lineHeight;
        var content = new StringBuilder();
        content.Append("BT /F1 10 Tf 16 ").Append(height - 24).Append(" Td ").Append(lineHeight).Append(" TL\n");
        foreach (string line in lines)
            content.Append('(').Append(EscapePdf(line)).Append(") Tj T*\n");
        content.Append("ET\n");
        byte[] stream = Encoding.ASCII.GetBytes(content.ToString());
        using (var output = new MemoryStream())
        {
            var offsets = new List<long> { 0 };
            WritePdf(output, "%PDF-1.4\n");
            WriteObject(output, offsets, 1, "<< /Type /Catalog /Pages 2 0 R >>");
            WriteObject(output, offsets, 2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
            WriteObject(output, offsets, 3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 226 " + height + "] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>");
            WriteObject(output, offsets, 4, "<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>");
            offsets.Add(output.Position);
            WritePdf(output, "5 0 obj\n<< /Length " + stream.Length + " >>\nstream\n");
            output.Write(stream, 0, stream.Length);
            WritePdf(output, "endstream\nendobj\n");
            long xref = output.Position;
            WritePdf(output, "xref\n0 6\n0000000000 65535 f \n");
            for (int i = 1; i <= 5; i++)
                WritePdf(output, offsets[i].ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
            WritePdf(output, "trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF");
            return output.ToArray();
        }
    }

    private static List<string> BuildReceiptLines(PosReceipt receipt)
    {
        var lines = new List<string>();
        lines.Add("PORTABLE KIOSK");
        lines.Add(receipt.Payment.PaymentMethod == "CASHLESS" ? "PAYMENT RECEIPT" : "CASH RECEIPT");
        lines.Add("--------------------------------");
        lines.Add("Receipt: #" + receipt.Order.OrderNumber);
        DateTime paidAt = receipt.Payment.PaidAt ?? receipt.Order.CreatedAt;
        lines.Add("Date: " + DateTime.SpecifyKind(paidAt, DateTimeKind.Utc)
            .AddHours(8).ToString("MMM d, yyyy h:mm tt", CultureInfo.GetCultureInfo("en-PH")));
        lines.AddRange(WrapReceiptText("Issued by: " + (string.IsNullOrWhiteSpace(receipt.IssuedByName)
            ? "Not recorded" : receipt.IssuedByName)));
        lines.AddRange(WrapReceiptText("Order: " + DescribeOrder(receipt.Order).Replace(" · ", " / ")));
        lines.Add("--------------------------------");
        int itemAreaStart = lines.Count;
        foreach (CartItem item in receipt.Items)
        {
            lines.AddRange(WrapReceiptText(item.Quantity + " x " + item.ProductName));
            lines.Add(ReceiptAmountLine(item.DisplaySize, item.LineTotal));
        }
        // Reserve two compact text lines for each of five items.
        // Extra space stays below the items, never between them.
        const int minimumItemLines = 5 * 2;
        while (lines.Count - itemAreaStart < minimumItemLines)
            lines.Add(string.Empty);
        lines.Add("--------------------------------");
        lines.Add(ReceiptAmountLine("TOTAL", receipt.Payment.Amount));
        lines.Add("--------------------------------");
        if (receipt.Payment.PaymentMethod == "CASHLESS")
            lines.Add("Payment: Cashless (simulated)");
        else
        {
            lines.Add("Payment: Cash at counter");
            lines.Add(ReceiptAmountLine("Cash received", receipt.Tendered));
            lines.Add(ReceiptAmountLine("Change", receipt.Change));
        }
        lines.Add("--------------------------------");
        lines.Add(string.Empty);
        lines.Add("THANK YOU FOR YOUR ORDER!");
        lines.Add("Please keep this receipt.");
        return lines.Select(ReceiptAscii).ToList();
    }

    private static string ReceiptAscii(string value)
    {
        return new string((value ?? string.Empty)
            .Select(c => c >= 32 && c <= 126 ? c : '?').ToArray());
    }

    private static IEnumerable<string> WrapReceiptText(string value)
    {
        string remaining = (value ?? string.Empty).Trim();
        while (remaining.Length > 32)
        {
            int split = remaining.LastIndexOf(' ', 32);
            if (split <= 0) split = 32;
            yield return remaining.Substring(0, split);
            remaining = remaining.Substring(split).TrimStart();
        }
        if (remaining.Length > 0) yield return remaining;
    }

    private static string ReceiptAmountLine(string label, decimal amount)
    {
        string value = "PHP " + amount.ToString("N2", CultureInfo.GetCultureInfo("en-PH"));
        string shortLabel = Truncate(label, 32 - value.Length - 1);
        int spaces = Math.Max(1, 32 - shortLabel.Length - value.Length);
        return shortLabel + new string(' ', spaces) + value;
    }

    private static string Truncate(string value, int length)
    {
        value = value ?? string.Empty;
        return value.Length <= length ? value : value.Substring(0, length - 1) + "~";
    }

    private static string EscapePdf(string value)
    {
        var result = new StringBuilder();
        foreach (char c in value ?? string.Empty)
        {
            if (c == '(' || c == ')' || c == '\\') result.Append('\\');
            result.Append(c >= 32 && c <= 126 ? c : '?');
        }
        return result.ToString();
    }

    private static void WritePdf(Stream stream, string value)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(value);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static void WriteObject(Stream stream, List<long> offsets, int number, string value)
    {
        offsets.Add(stream.Position);
        WritePdf(stream, number + " 0 obj\n" + value + "\nendobj\n");
    }

    private static List<string> BuildPaymentReceiptLines(PosSale sale)
    {
        var lines = new List<string> { "PORTABLE KIOSK", "ORDER PREVIEW", "--------------------------------" };
        lines.AddRange(WrapReceiptText(sale.SourceOrderID.HasValue
            ? "Kiosk order: #" + sale.SourceOrderNumber
            : "New counter order"));
        lines.AddRange(WrapReceiptText(DescribeOrder(sale).Replace(" · ", " / ")));
        lines.Add("--------------------------------");
        int itemAreaStart = lines.Count;
        foreach (CartItem item in sale.Cart.Items)
        {
            lines.AddRange(WrapReceiptText(item.Quantity + " x " + item.ProductName));
            lines.Add(ReceiptAmountLine(item.DisplaySize, item.LineTotal));
        }
        while (lines.Count - itemAreaStart < 10) lines.Add(string.Empty);
        lines.Add("--------------------------------");
        lines.Add(ReceiptAmountLine("TOTAL DUE", sale.Cart.TotalAmount));
        lines.Add("--------------------------------");
        lines.Add("Payment: Cash at counter");
        return lines;
    }

    public static string DescribeOrder(PosSale sale)
    {
        return Humanize(sale.OrderType) + " · " +
            DescribeFulfillment(
                sale.FulfillmentMethod, sale.TableNumber);
    }

    private static string DescribeOrder(Order order)
    {
        return Humanize(order.OrderType) + " · " +
            DescribeFulfillment(
                order.FulfillmentMethod, order.TableNumber);
    }

    private static string DescribeFulfillment(
        string fulfillment, string tableNumber)
    {
        if (fulfillment == "TABLE_SERVICE")
        {
            return string.IsNullOrWhiteSpace(tableNumber)
                ? "Table service"
                : "Table service · locator " + tableNumber;
        }

        return "Counter pickup";
    }

    private static string Humanize(string value)
    {
        return string.Equals(value, "DINE_IN", StringComparison.OrdinalIgnoreCase)
            ? "Dine in"
            : string.Equals(value, "TAKEOUT", StringComparison.OrdinalIgnoreCase)
                ? "Takeout"
                : value ?? string.Empty;
    }
}
