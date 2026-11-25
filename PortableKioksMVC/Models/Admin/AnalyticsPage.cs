using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using PortableKiosk.Core.Models;

namespace PortableKioksMVC.Models.Admin;

public sealed class AnalyticsPage(AnalyticsReport report, string period, DateTime start, DateTime end)
{
    private static readonly CultureInfo PhilippineCulture = CultureInfo.GetCultureInfo("en-PH");
    public static IReadOnlyDictionary<string, string> PeriodNames { get; } = new Dictionary<string, string>
    {
        ["today"] = "Today",
        ["week"] = "Last 7 days",
        ["month"] = "This month",
        ["year"] = "This year"
    };

    public AnalyticsReport Report => report;
    public string Period => period;
    public string PeriodLabel => $"{start.ToString("MMM d, yyyy", PhilippineCulture)} – {end.AddDays(-1).ToString("MMM d, yyyy", PhilippineCulture)}";
    private bool Monthly => (end - start).TotalDays > 90;
    public string TrendGranularity => Monthly ? "Monthly" : "Daily";
    public string TrendSvg => report.Trend.Count == 0 ? "" : BuildTrendSvg(start, end, Monthly);
    public string OutcomeChart => report.PlacedOrders == 0 ? "" : BuildOutcomeChart();
    public int OtherOrders => Math.Max(0, report.PlacedOrders - report.ConvertedOrders - report.ExpiredOrders);
    public string ExpiredPercent => (report.PlacedOrders == 0 ? 0 : 100m * report.ExpiredOrders / report.PlacedOrders).ToString("N1", PhilippineCulture) + "%";
    public string ConversionPercent => report.ConversionRate.ToString("N1", PhilippineCulture) + "%";
    public string CashlessPercent => (report.TotalSales == 0 ? 0 : 100m *
        report.PaymentMethods.Where(payment => payment.Method == "CASHLESS").Sum(payment => payment.Sales) / report.TotalSales)
        .ToString("N0", PhilippineCulture) + "%";
    public static string Count(int value) => value.ToString("N0", PhilippineCulture);

    private string BuildTrendSvg(DateTime start, DateTime end, bool monthly)
    {
        Dictionary<DateTime, decimal> values = report.Trend.ToDictionary(point => point.Date, point => point.Sales);
        List<AnalyticsTrendPoint> points = new List<AnalyticsTrendPoint>();
        for (DateTime date = start; date < end; date = monthly ? date.AddMonths(1) : date.AddDays(1))
        {
            decimal sales;
            values.TryGetValue(date, out sales);
            points.Add(new AnalyticsTrendPoint { Date = date, Sales = sales });
        }

        decimal max = points.Max(point => point.Sales);
        Func<double, string> number = value => value.ToString("0.##", CultureInfo.InvariantCulture);
        Func<int, double> x = index => points.Count == 1 ? 430 : 100d + 665d * index / (points.Count - 1);
        Func<decimal, double> y = sales => 190d - (max == 0 ? 0 : 145d * (double)(sales / max));
        StringBuilder line = new StringBuilder();
        for (int i = 0; i < points.Count; i++)
            line.Append(i == 0 ? "M " : " L ").Append(number(x(i))).Append(' ').Append(number(y(points[i].Sales)));
        string area = line + " L " + number(x(points.Count - 1)) + " 190 L " + number(x(0)) + " 190 Z";
        StringBuilder svg = new StringBuilder("<svg viewBox=\"0 0 800 240\" class=\"block w-full\" style=\"min-width:560px\" role=\"group\" aria-label=\"Paid sales trend; select a point for source records\" xmlns=\"http://www.w3.org/2000/svg\">");
        svg.Append("<title>Paid sales trend</title>");
        foreach (int level in new[] { 0, 1, 2 })
        {
            double gridY = 45 + level * 72.5;
            decimal gridValue = max * (2 - level) / 2;
            svg.Append("<line x1=\"100\" x2=\"765\" y1=\"").Append(number(gridY)).Append("\" y2=\"").Append(number(gridY)).Append("\" stroke=\"#e2e8f0\"/>");
            svg.Append("<text x=\"88\" y=\"").Append(number(gridY + 4)).Append("\" text-anchor=\"end\" fill=\"#64748b\" font-size=\"11\">").Append(HtmlEncoder.Default.Encode(ShortMoney(gridValue))).Append("</text>");
        }
        svg.Append("<path d=\"").Append(area).Append("\" fill=\"#dbeafe\"/>");
        svg.Append("<path d=\"").Append(line).Append("\" fill=\"none\" stroke=\"#2563eb\" stroke-width=\"3\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>");
        for (int i = 0; i < points.Count; i++)
        {
            string label = points[i].Date.ToString(monthly ? "MMMM yyyy" : "MMM d, yyyy", PhilippineCulture) + ": " + Money(points[i].Sales) + "; view records";
            svg.Append("<g class=\"analytics-point\" tabindex=\"0\" role=\"button\" aria-haspopup=\"dialog\" data-analytics-kind=\"trend\" data-analytics-key=\"")
                .Append(points[i].Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("\" aria-label=\"")
                .Append(HtmlEncoder.Default.Encode(label)).Append("\"><title>").Append(HtmlEncoder.Default.Encode(label)).Append("</title>")
                .Append("<circle cx=\"").Append(number(x(i))).Append("\" cy=\"").Append(number(y(points[i].Sales))).Append("\" r=\"3.5\" fill=\"#2563eb\"/>")
                .Append("<rect x=\"").Append(number(x(i) - 10)).Append("\" y=\"").Append(number(y(points[i].Sales) - 22))
                .Append("\" width=\"20\" height=\"44\" fill=\"transparent\"/></g>");
        }
        foreach (int i in new[] { 0, points.Count / 2, points.Count - 1 }.Distinct())
            svg.Append("<text x=\"").Append(number(x(i))).Append("\" y=\"220\" text-anchor=\"middle\" fill=\"#64748b\" font-size=\"11\">")
                .Append(HtmlEncoder.Default.Encode(points[i].Date.ToString(monthly ? "MMM" : "MMM d", PhilippineCulture))).Append("</text>");
        svg.Append("</svg>");
        return svg.ToString();
    }

    private static string ShortMoney(decimal value)
    {
        return value >= 1000000 ? "₱" + (value / 1000000m).ToString("0.#", PhilippineCulture) + "m"
            : value >= 1000 ? "₱" + (value / 1000m).ToString("0.#", PhilippineCulture) + "k"
            : "₱" + value.ToString("0", PhilippineCulture);
    }

    public string Money(object value) { return Convert.ToDecimal(value).ToString("C2", PhilippineCulture); }
    public string PaymentName(object value) { return Convert.ToString(value) == "CASHLESS" ? "Cashless" : "Cash counter"; }
    public string PaymentDotClass(object value) { return Convert.ToString(value) == "CASHLESS" ? "size-2 rounded-full bg-blue-600" : "size-2 rounded-full bg-slate-400"; }
    public string PopularWidth(object value)
    {
        int max = report.PopularProducts.Count == 0 ? 0 : report.PopularProducts.Max(product => product.Units);
        return "width:" + (max == 0 ? 0 : 100 * Convert.ToInt32(value) / max).ToString(CultureInfo.InvariantCulture) + "%";
    }

    private string BuildOutcomeChart()
    {
        string[] labels = { "Paid", "Expired", "Awaiting payment" };
        string[] colors = { "bg-emerald-600", "bg-amber-500", "bg-slate-400" };
        int[] counts = { report.ConvertedOrders, report.ExpiredOrders,
            Math.Max(0, report.PlacedOrders - report.ConvertedOrders - report.ExpiredOrders) };
        StringBuilder chart = new StringBuilder("<div class=\"mt-6 space-y-5\" role=\"figure\" aria-label=\"Order outcomes as a percentage of placed orders\">");
        for (int i = 0; i < labels.Length; i++)
        {
            decimal percentage = report.PlacedOrders == 0 ? 0 : 100m * counts[i] / report.PlacedOrders;
            string detail = counts[i].ToString("N0", PhilippineCulture) + " orders · " + percentage.ToString("N1", PhilippineCulture) + "%";
            string kind = i == 0 ? "converted" : i == 1 ? "expired" : "awaiting";
            chart.Append("<button type=\"button\" class=\"analytics-row\" data-analytics-kind=\"").Append(kind).Append("\" aria-haspopup=\"dialog\"><span class=\"mb-2 flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1 text-sm\"><span class=\"font-medium text-slate-700\">")
                .Append(labels[i]).Append("</span><span class=\"tabular-nums text-slate-600\">").Append(HtmlEncoder.Default.Encode(detail))
                .Append("</span></span><span class=\"block h-7 overflow-hidden rounded-md bg-slate-100\" role=\"img\" aria-label=\"")
                .Append(HtmlEncoder.Default.Encode(labels[i] + ": " + detail))
                .Append("\"><span class=\"block h-full ").Append(colors[i]).Append("\" style=\"width:")
                .Append(Math.Min(100m, Math.Max(0m, percentage)).ToString("0.##", CultureInfo.InvariantCulture)).Append("%\"></span></span></button>");
        }
        return chart.Append("<div class=\"flex justify-between text-xs tabular-nums text-slate-500\" aria-hidden=\"true\"><span>0%</span><span>50%</span><span>100%</span></div></div>").ToString();
    }

    public string CategoryWidth(object value)
    {
        decimal max = report.Categories.Count == 0 ? 0 : report.Categories.Max(category => category.Revenue);
        decimal percent = max == 0 ? 0 : 100m * Convert.ToDecimal(value) / max;
        return "width:" + percent.ToString("0.##", CultureInfo.InvariantCulture) + "%";
    }

    public string CategoryBarLabel(object name, object revenue, object units)
    {
        return Convert.ToString(name) + ": " + Money(revenue) + ", " + Convert.ToString(units) + " units";
    }

    public string PaymentDonutSegments()
    {
        var svg = new StringBuilder("<svg viewBox=\"0 0 176 176\" class=\"absolute inset-0 size-44\" role=\"group\" aria-label=\"Payment method segments\">");
        double angle = -Math.PI / 2;
        Func<double, double, string> point = (radius, radians) =>
            (88 + radius * Math.Cos(radians)).ToString("0.###", CultureInfo.InvariantCulture) + " " +
            (88 + radius * Math.Sin(radians)).ToString("0.###", CultureInfo.InvariantCulture);
        if (report == null || report.TotalSales == 0)
            return svg.Append("<circle cx=\"88\" cy=\"88\" r=\"74\" fill=\"none\" stroke=\"#e2e8f0\" stroke-width=\"28\"/></svg>").ToString();
        foreach (string method in new[] { "CASHLESS", "CASH_COUNTER" })
        {
            decimal amount = report.PaymentMethods.Where(row => row.Method == method).Sum(row => row.Sales);
            if (amount == 0) continue;
            double sweep = 2 * Math.PI * (double)(amount / report.TotalSales);
            string color = method == "CASHLESS" ? "#2563eb" : "#94a3b8";
            string label = PaymentName(method) + ": " + Money(amount) + "; view records";
            svg.Append("<g class=\"analytics-point\" tabindex=\"0\" role=\"button\" aria-haspopup=\"dialog\" data-analytics-kind=\"payment\" data-analytics-key=\"")
                .Append(method).Append("\" aria-label=\"").Append(HtmlEncoder.Default.Encode(label)).Append("\"><title>")
                .Append(HtmlEncoder.Default.Encode(label)).Append("</title>");
            if (amount == report.TotalSales)
                svg.Append("<circle cx=\"88\" cy=\"88\" r=\"74\" fill=\"none\" stroke=\"").Append(color).Append("\" stroke-width=\"28\"/>");
            else
            {
                string large = sweep > Math.PI ? "1" : "0";
                svg.Append("<path fill=\"").Append(color).Append("\" d=\"M ").Append(point(88, angle)).Append(" A 88 88 0 ").Append(large)
                    .Append(" 1 ").Append(point(88, angle + sweep)).Append(" L ").Append(point(60, angle + sweep))
                    .Append(" A 60 60 0 ").Append(large).Append(" 0 ").Append(point(60, angle)).Append(" Z\"/>");
            }
            svg.Append("</g>");
            angle += sweep;
        }
        return svg.Append("</svg>").ToString();
    }

    public string PaymentDonutLabel()
    {
        if (report == null || report.TotalSales == 0) return "No paid sales";
        return "Cashless " + CashlessPercent + " of paid sales; remaining sales by cash counter";
    }

}
