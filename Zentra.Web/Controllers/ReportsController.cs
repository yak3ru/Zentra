using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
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
    IConfiguration config,
    IHttpClientFactory clients
) : PortalController
{
    // Check if AI integration is enabled and configured.
    private bool Enabled =>
        config.GetValue<bool>("AI:Enabled") &&
        !string.IsNullOrWhiteSpace(config["AI:ApiKey"]) &&
        !string.IsNullOrWhiteSpace(config["AI:Model"]);

    // Retrieve requests submitted within the selected year.
    private IQueryable<WorkforceRequest> YearQuery(int year)
    {
        var startDate = new DateTime(year, 1, 1).AddHours(-8);
        var endDate = new DateTime(year + 1, 1, 1).AddHours(-8);

        return access.Requests()
            .Where(r =>
                r.SubmittedAtUtc >= startDate &&
                r.SubmittedAtUtc < endDate);
    }

    // Validate the selected year.
    private static int SafeYear(int? year)
    {
        return year is >= 1900 and <= 2100
            ? year.Value
            : Rules.ManilaNow.Year;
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

            AIEnabled = Enabled,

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
        int year,
        CancellationToken cancellationToken)
    {
        if (!Enabled)
        {
            return Json(new
            {
                ok = false,
                message = "AI insights are disabled or not configured. Reports remain available."
            });
        }

        var selectedYear = SafeYear(year);

        // Retrieve aggregated request statistics.
        var counts = await YearQuery(selectedYear)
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
            .ToListAsync(cancellationToken);

        // Require sufficient aggregate data.
        if (counts.Sum(c => c.Count) < 5)
        {
            return Json(new
            {
                ok = false,
                message = "Not enough aggregate data to generate an insight."
            });
        }

        try
        {
            // Only anonymous totals by type and status are transmitted.
            // No employee names, departments, or request reasons are sent.

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.openai.com/v1/chat/completions"
            );

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    config["AI:ApiKey"]
                );

            var aggregateData = JsonSerializer.Serialize(new
            {
                year = selectedYear,
                totals = counts
            });

            request.Content = JsonContent.Create(new
            {
                model = config["AI:Model"],

                messages = new[]
                {
                    new
                    {
                        role = "system",

                        content =
                            "Summarize aggregate workforce request counts " +
                            "in 2–4 plain-text sentences. Do not infer " +
                            "individual behavior, make employment decisions, " +
                            "rank employees or claim causality. Flag limited data."
                    },

                    new
                    {
                        role = "user",
                        content = aggregateData
                    }
                }
            });

            // Configure and send the AI request.
            var client = clients.CreateClient();

            client.Timeout = TimeSpan.FromSeconds(20);

            using var response = await client.SendAsync(
                request,
                cancellationToken
            );

            if (!response.IsSuccessStatusCode)
            {
                return Json(new
                {
                    ok = false,
                    message = "AI service unavailable. Try again later."
                });
            }

            // Read the AI-generated response.
            var responseContent = await response.Content
                .ReadAsStringAsync(cancellationToken);

            using var document = JsonDocument.Parse(responseContent);

            var insight = document.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            return Json(new
            {
                ok = true,
                message = insight
            });
        }
        catch (Exception ex) when (
            ex is HttpRequestException or
            TaskCanceledException or
            JsonException or
            KeyNotFoundException or
            InvalidOperationException or
            IndexOutOfRangeException)
        {
            return Json(new
            {
                ok = false,
                message = "AI service unavailable. Reports are unaffected."
            });
        }
    }
}