using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;
using Zentra.Web.Services;
using Zentra.Web.ViewModels;

namespace Zentra.Web.Controllers;

public class HomeController(
    ApplicationDbContext db,
    PortalAccess access,
    IConfiguration config
) : PortalController
{
    public async Task<IActionResult> Index()
    {
        var q = access.Requests();
        var year = Rules.LocalNow.Year;

        var counts = await q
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

        int Count(string status, string? kind = null)
        {
            return counts
                .Where(c =>
                    c.Status == status &&
                    (kind == null || kind == c.RequestType))
                .Sum(c => c.Count);
        }

        var name = User.Identity?.Name?.Split(' ')[0] ?? "there";

        var greeting = Rules.LocalNow.Hour < 12
            ? "morning"
            : Rules.LocalNow.Hour < 18
                ? "afternoon"
                : "evening";

        var model = new DashboardPage
        {
            Title = $"Good {greeting}, {name}",

            Subtitle = access.Role == Roles.Employee
                ? $"Here is your workforce request overview for {year}."
                : access.Role == Roles.Manager
                    ? "Here is your department request overview."
                    : "Here is your organization-wide workforce overview."
        };

        // Employee Dashboard
        if (access.Role == Roles.Employee)
        {
            var balance = await access.Balances()
                .Include(b => b.LeaveType)
                .Where(b =>
                    b.LeaveYear == year &&
                    b.LeaveType.IsBalanceLimited)
                .OrderByDescending(b =>
                    b.LeaveType.Name == "Vacation Leave")
                .FirstOrDefaultAsync();

            var minutes = await q
                .Where(r =>
                    r.Status == States.Approved &&
                    r.Overtime != null &&
                    r.Overtime.WorkDate.Year == year)
                .SumAsync(r => (int?)r.Overtime!.DurationMinutes)
                ?? 0;

            model.Metrics =
            [
                new(
                    balance?.LeaveType.Name ?? "Leave balance",

                    balance == null
                        ? "—"
                        : $"{balance.Remaining:0.##} days",

                    balance == null
                        ? "No entitlement configured"
                        : $"{balance.UsedDays:0.##} of " +
                          $"{balance.EntitlementDays:0.##} days used",

                    "▣"
                ),

                new(
                    "Pending requests",
                    Count(States.Pending).ToString(),
                    "Awaiting review"
                ),

                new(
                    "Approved requests",
                    Count(States.Approved).ToString(),
                    "Across all request types",
                    "✓"
                ),

                new(
                    "Overtime approved",
                    $"{minutes / 60m:0.##} hrs",
                    "Recorded request duration"
                )
            ];

            model.QuickActions =
            [
                new(
                    "Apply for leave",
                    "Request days away from work",
                    "/Requests/Create?kind=Leave",
                    "▣"
                ),

                new(
                    "Request overtime",
                    "Request additional work hours",
                    "/Requests/Create?kind=Overtime",
                    "◷"
                ),

                new(
                    "Request undertime",
                    "Request an earlier departure",
                    "/Requests/Create?kind=Undertime",
                    "◷"
                )
            ];

            model.TableLink = "/Requests/Index";
        }

        // Manager Dashboard
        else if (access.Role == Roles.Manager)
        {
            model.Metrics =
            [
                new(
                    "Pending requests",
                    Count(States.Pending).ToString(),
                    "Awaiting your review"
                ),

                new(
                    "Leave pending",
                    Count(States.Pending, "Leave").ToString(),
                    "Applications for time away",
                    "▣"
                ),

                new(
                    "Overtime pending",
                    Count(States.Pending, "Overtime").ToString(),
                    "Additional work hours"
                ),

                new(
                    "Undertime pending",
                    Count(States.Pending, "Undertime").ToString(),
                    "Early departure requests"
                )
            ];

            var departments = await db.Departments
                .Where(d =>
                    d.ManagerUserId == access.Id &&
                    d.IsActive)
                .Select(d => d.Name)
                .ToListAsync();

            model.Subtitle = departments.Count == 0
                ? "No assigned active department. Contact your administrator."
                : $"Here is your department request overview: " +
                  $"{string.Join(", ", departments)}.";

            model.QuickActions =
            [
                new(
                    "Review pending requests",
                    "Open your review queue",
                    "/Requests/Index?status=Pending",
                    "▤"
                ),

                new(
                    "View employees",
                    "Browse your department",
                    "/Directory/Employees",
                    "♙"
                ),

                new(
                    "View request history",
                    "Review completed decisions",
                    "/Requests/Index?history=true",
                    "◷"
                )
            ];

            model.TableTitle = "Recent pending requests";
            model.TableLink = "/Requests/Index?status=Pending";

            q = q.Where(r => r.Status == States.Pending);
        }

        // Administrator Dashboard
        else
        {
            int employees = await db.Employees.CountAsync();

            int active = await db.Employees
                .CountAsync(e => e.EmploymentStatus == "Active");

            int activeDepartments = await db.Departments
                .CountAsync(d => d.IsActive);

            int activeAccounts = await db.Users
                .CountAsync(u => u.IsActive);

            model.Metrics =
            [
                new(
                    "Employees",
                    employees.ToString(),
                    $"{active} active / {employees - active} inactive",
                    "♙"
                ),

                new(
                    "Departments",
                    activeDepartments.ToString(),
                    "Active departments",
                    "▦"
                ),

                new(
                    "Active accounts",
                    activeAccounts.ToString(),
                    "All roles",
                    "♙"
                ),

                new(
                    "Pending requests",
                    Count(States.Pending).ToString(),
                    "Managers or administrators review"
                )
            ];

            model.QuickActions =
            [
                new(
                    "Add employee",
                    "Create personnel and login",
                    "/Admin/EmployeeEdit",
                    "♙"
                ),

                new(
                    "Manage departments",
                    "Assign managers",
                    "/Admin/Departments",
                    "▦"
                ),

                new(
                    "Adjust leave balance",
                    "Manage entitlement",
                    "/Directory/Balances",
                    "▣"
                )
            ];

            var departments = await db.Departments
                .Include(d => d.Manager)
                .Include(d => d.Employees)
                .OrderBy(d => d.Name)
                .ToListAsync();

            var pending = await db.Requests
                .Where(r => r.Status == States.Pending)
                .GroupBy(r => r.Employee.DepartmentId)
                .Select(g => new
                {
                    Id = g.Key,
                    Count = g.Count()
                })
                .ToListAsync();

            model.TableTitle = "Department overview";
            model.TableLink = "/Admin/Departments";

            model.Table = new()
            {
                Headers =
                [
                    "Department",
                    "Employees",
                    "Active manager",
                    "Pending requests",
                    "Action"
                ],

                Rows = departments.Select(d => new[]
                {
                    Link(
                        d.Name,
                        $"/Admin/DepartmentDetails/{d.DepartmentId}"
                    ),

                    Text(d.Employees.Count.ToString()),

                    Text(d.Manager?.DisplayName),

                    Text(
                        (pending.FirstOrDefault(p =>
                            p.Id == d.DepartmentId)?.Count ?? 0)
                            .ToString()
                    ),

                    Link(
                        "View",
                        $"/Admin/DepartmentDetails/{d.DepartmentId}"
                    )
                }).ToList(),

                Total = departments.Count,
                PageSize = Math.Max(departments.Count, 8)
            };

            return View(model);
        }

        // Recent requests for Employee and Manager dashboards
        var recent = await access.WithDetails(q)
            .AsNoTracking()
            .OrderByDescending(r => r.SubmittedAtUtc)
            .Take(3)
            .ToListAsync();

        model.Table = new()
        {
            Headers = RequestHeaders(access.Role),

            Rows = recent
                .Select(r => RequestRow(r, access.Role))
                .ToList(),

            Total = recent.Count,
            PageSize = 8
        };

        return View(model);
    }

    // User Profile
    public async Task<IActionResult> Profile()
    {
        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.Employee)
                .ThenInclude(e => e!.Department)
            .SingleAsync(u => u.UserId == access.Id);

        var fields = new List<InfoField>
        {
            new("Personnel ID", user.PersonnelId),
            new("Display name", user.DisplayName),
            new("Role", user.Role),
            new("Account status", Active(user.IsActive))
        };

        if (user.Employee is { } employee)
        {
            fields.AddRange(
            [
                new("Department", employee.Department.Name),
                new("First name", employee.FirstName),
                new("Last name", employee.LastName),

                new(
                    "Date hired",
                    employee.DateHired.ToString("dd MMM yyyy")
                ),

                new(
                    "Employment status",
                    employee.EmploymentStatus
                )
            ]);
        }

        if (user.Role == Roles.Manager)
        {
            var departments = await db.Departments
                .Where(d =>
                    d.ManagerUserId == user.UserId &&
                    d.IsActive)
                .Select(d => d.Name)
                .ToListAsync();

            fields.Add(new(
                "Assigned departments",
                string.Join(", ", departments)
            ));
        }

        var model = new DetailPage
        {
            Title = "My profile",

            Subtitle =
                $"{user.DisplayName} • " +
                $"{user.PersonnelId} • " +
                $"{user.Role}",

            BackUrl = "/",
            Status = Active(user.IsActive),
            Fields = fields,

            Links =
            [
                new(
                    "Change password",
                    "",
                    "/Account/ChangePassword"
                ),

                new(
                    "Contact & help",
                    "",
                    "/Home/Contact"
                )
            ],

            Notes =
            [
                new(
                    user.Role == Roles.Admin ? "Account management" : "Read only",
                    user.Role switch
                    {
                        Roles.Admin => "Manage your account details through Account Management.",
                        Roles.Manager => "Contact your administrator to update your account details.",
                        _ => "Contact your administrator to correct your personnel record."
                    }
                )
            ]
        };

        if (user.Role == Roles.Admin)
        {
            model.Links.Insert(0, new QuickAction(
                "Edit account",
                "",
                $"/Admin/AccountEdit/{user.UserId}"
            ));
        }

        return View("~/Views/Shared/DetailPage.cshtml", model);
    }

    // About Page
    public IActionResult About()
    {
        ViewBag.Authors = config["Zentra:ProjectAuthors"];

        return View();
    }

    // Contact and Help Page
    [AllowAnonymous]
    public IActionResult Contact()
    {
        ViewBag.Contact = config["Zentra:Contact"];

        return View();
    }

    // Error Page
    [AllowAnonymous]
    public IActionResult Error()
    {
        Response.StatusCode = 500;

        return View();
    }
}