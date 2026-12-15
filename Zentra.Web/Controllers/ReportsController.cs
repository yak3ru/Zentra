using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Zentra.Web.Models;
using Zentra.Web.Services;
using Zentra.Web.ViewModels;

namespace Zentra.Web.Controllers;

[Authorize(Roles = Roles.Manager + "," + Roles.Admin)]
public class ReportsController(
    PortalAccess access,
    IWorkforceInsightsService insights
) : PortalController
{
    // Retrieve requests submitted within the selected Asia/Manila calendar year.
    private IQueryable<WorkforceRequest> YearQuery(int year)
    {
        var localStart = DateTime.SpecifyKind(new DateTime(year, 1, 1), DateTimeKind.Unspecified);
        var localEnd = DateTime.SpecifyKind(new DateTime(year + 1, 1, 1), DateTimeKind.Unspecified);
        var startDate = TimeZoneInfo.ConvertTimeToUtc(localStart, Rules.ManilaZone);
        var endDate = TimeZoneInfo.ConvertTimeToUtc(localEnd, Rules.ManilaZone);

        return access.Requests()
            .Where(r =>
                r.SubmittedAtUtc >= startDate &&
                r.SubmittedAtUtc < endDate);
    }

    // Validate the selected year, defaulting to the current Asia/Manila year.
    private static int SafeYear(int? year)
    {
        return year is >= 1900 and <= 2100
            ? year.Value
            : Rules.LocalNow.Year;
    }

    // Reports Dashboard
    public async Task<IActionResult> Index(int? year)
    {
        var selectedYear = SafeYear(year);

        var query = YearQuery(selectedYear);

        // Count requests by status and request type.
        var counts = await query
            .GroupBy(r => new
            {
                r.Status,
                r.RequestType
            })
            .Select(g => new
            {
                g.Key.Status,
                g.Key.RequestType,
                Count = g.Count()
            })
            .ToListAsync();

        // Group request statistics by department.
        var grouped = await query
            .GroupBy(r => r.Employee.Department.Name)
            .OrderBy(g => g.Key)
            .Select(g => new
            {
                Name = g.Key,

                Total = g.Count(),

                Pending = g.Count(r =>
                    r.Status == States.Pending),

                Approved = g.Count(r =>
                    r.Status == States.Approved),

                Rejected = g.Count(r =>
                    r.Status == States.Rejected),

                Cancelled = g.Count(r =>
                    r.Status == States.Cancelled)
            })
            .ToListAsync();

        // Calculate approved overtime duration.
        var overtimeMinutes = await query
            .Where(r =>
                r.Status == States.Approved &&
                r.Overtime != null)
            .SumAsync(r => (int?)r.Overtime!.DurationMinutes)
            ?? 0;

        // Calculate approved chargeable leave days.
        var leaveDays = await query
            .Where(r =>
                r.Status == States.Approved &&
                r.Leave != null)
            .SumAsync(r => (decimal?)r.Leave!.ChargeableDays)
            ?? 0;

        var totalRequests = counts.Sum(c => c.Count);

        var pendingRequests = counts
            .Where(c => c.Status == States.Pending)
            .Sum(c => c.Count);

        // Prepare the reports page.
        var model = new ReportPage
        {
            Year = selectedYear,

            Scope = access.Role == Roles.Admin
                ? "Organization-wide"
                : "Assigned departments",

            AIEnabled = insights.IsEnabled,

            Metrics =
            [
                new(
                    "Total requests",
                    totalRequests.ToString(),
                    "Submitted in selected year"
                ),

                new(
                    "Pending",
                    pendingRequests.ToString(),
                    "Awaiting review"
                ),

                new(
                    "Approved leave",
                    $"{leaveDays:0.##} days",
                    "Requested chargeable days"
                ),

                new(
                    "Approved overtime",
                    $"{overtimeMinutes / 60m:0.##} hrs",
                    "Requested duration"
                )
            ],

            Statuses = States.All
                .Select(status => new Metric(
                    status,

                    counts
                        .Where(c => c.Status == status)
                        .Sum(c => c.Count)
                        .ToString(),

                    "Requests"
                ))
                .ToList(),

            Table = new()
            {
                Headers =
                [
                    "Department",
                    "Total",
                    "Pending",
                    "Approved",
                    "Rejected",
                    "Cancelled"
                ],

                Rows = grouped
                    .Select(g => new[]
                    {
                        Text(g.Name),
                        Text(g.Total.ToString()),
                        Text(g.Pending.ToString()),
                        Text(g.Approved.ToString()),
                        Text(g.Rejected.ToString()),
                        Text(g.Cancelled.ToString())
                    })
                    .ToList(),

                Total = grouped.Count,
                PageSize = Math.Max(8, grouped.Count)
            }
        };

        return View(model);
    }

    // AI Workforce Insights
    [HttpPost]
    public async Task<IActionResult> Insights(
        int? year,
        CancellationToken cancellationToken)
    {
        var selectedYear = SafeYear(year);

        if (!insights.IsEnabled)
        {
            return InsightResponse(
                selectedYear,
                new WorkforceInsightResult(
                    false,
                    "AI insights are disabled or not configured. Reports remain available."));
        }

        // Retrieve scoped aggregated request statistics only.
        var counts = await YearQuery(selectedYear)
            .GroupBy(r => new
            {
                r.Status,
                r.RequestType
            })
            .Select(g => new WorkforceAggregateCount(
                g.Key.Status,
                g.Key.RequestType,
                g.Count()))
            .ToListAsync(cancellationToken);

        var result = await insights.GenerateAsync(
            selectedYear,
            counts,
            cancellationToken);

        return InsightResponse(selectedYear, result);
    }

    private IActionResult InsightResponse(int selectedYear, WorkforceInsightResult result)
    {
        bool expectsJson =
            string.Equals(
                Request.Headers["X-Requested-With"],
                "fetch",
                StringComparison.OrdinalIgnoreCase) ||
            Request.Headers.Accept.Any(a =>
                a is not null &&
                a.Contains("application/json", StringComparison.OrdinalIgnoreCase));

        if (expectsJson)
        {
            return Json(new
            {
                ok = result.Ok,
                message = result.Message
            });
        }

        TempData["AiOk"] = result.Ok;
        TempData["AiMessage"] = result.Message;

        return RedirectToAction(nameof(Index), new { year = selectedYear });
    }
}
