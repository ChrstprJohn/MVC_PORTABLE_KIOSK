using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PortableKiosk.Core.Services;
using PortableKioksMVC.Models.Admin;

namespace PortableKioksMVC.Controllers;

public partial class AdminController
{
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private static readonly JsonSerializerOptions AnalyticsJson = new();

    [HttpGet]
    public IActionResult Analytics([FromServices] AnalyticsService service, string? period)
    {
        var normalized = AnalyticsService.NormalizePeriod(period);
        AnalyticsService.GetDateRange(normalized, out var start, out var end);
        return View(new AnalyticsPage(service.GetReport(start, end), normalized, start, end));
    }

    [HttpGet]
    public IActionResult ExportAnalytics(
        [FromServices] AnalyticsService service, [FromServices] AnalyticsExcelExportService excel,
        string? period, string? startDate, string? endDate)
    {
        if (string.Equals(period, "custom", StringComparison.OrdinalIgnoreCase))
        {
            if (!DateOnly.TryParseExact(startDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from) ||
                !DateOnly.TryParseExact(endDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var through) ||
                from < new DateOnly(1900, 1, 1) || through == DateOnly.MaxValue ||
                through < from || through.DayNumber - from.DayNumber >= AnalyticsService.MaxReportDays)
            {
                return BadRequest($"Choose a valid start and end date, in order, spanning up to {AnalyticsService.MaxReportDays} days.");
            }

            var customStart = from.ToDateTime(TimeOnly.MinValue);
            var customEnd = through.AddDays(1).ToDateTime(TimeOnly.MinValue);
            var workbook = excel.CreateWorkbook(service.GetReport(customStart, customEnd), "Custom date range", customStart, customEnd);
            return File(workbook, ExcelContentType, FormattableString.Invariant($"analytics-{from:yyyyMMdd}-to-{through:yyyyMMdd}.xlsx"));
        }

        var normalized = AnalyticsService.NormalizePeriod(period);
        AnalyticsService.GetDateRange(normalized, out var start, out var end);
        var report = service.GetReport(start, end);
        return File(excel.CreateWorkbook(report, AnalyticsPage.PeriodNames[normalized], start, end),
            ExcelContentType, $"analytics-{normalized}-{end.AddDays(-1).ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.xlsx");
    }

    [HttpGet]
    public IActionResult AnalyticsDetails([FromServices] AnalyticsDetailService service,
        [FromServices] AnalyticsExcelExportService excel,
        [FromServices] ILogger<AdminController> logger, string? kind, string? key, string? period, string? export)
    {
        var normalized = AnalyticsService.NormalizePeriod(period);
        AnalyticsService.GetDateRange(normalized, out var start, out var end);
        try
        {
            var detail = service.GetDetail(kind, key, start, end);
            if (export == "xlsx")
                return File(excel.CreateDetailWorkbook(detail), ExcelContentType,
                    $"analytics-{kind}-{normalized}-{end.AddDays(-1).ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.xlsx");

            return new JsonResult(detail, AnalyticsJson);
        }
        catch (ArgumentException)
        {
            return new JsonResult(new { Error = "Invalid selection. Refresh the page." }, AnalyticsJson)
            {
                StatusCode = StatusCodes.Status400BadRequest
            };
        }
        catch (Microsoft.Data.SqlClient.SqlException exception)
        {
            logger.LogWarning(exception, "The analytics detail query failed.");
            return new JsonResult(new { Error = "Data failed to load. Try again." }, AnalyticsJson)
            {
                StatusCode = StatusCodes.Status500InternalServerError
            };
        }
    }
}
