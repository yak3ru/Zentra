using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;
using Zentra.Web.Services;
using Zentra.Web.ViewModels;

namespace Zentra.Web.Controllers;

public class DirectoryController(
    ApplicationDbContext db,
    PortalAccess access
) : PortalController
{
    [Authorize(Roles = Roles.Manager + "," + Roles.Admin)]
    public async Task<IActionResult> Employees(
        string? search,
        int? department,
        string? status,
        int page = 1)
    {
        var q = access.Employees();

        search = Query(search);
        status = Query(status);

        if (search != "")
        {
            q = q.Where(e =>
                e.User.PersonnelId.Contains(search) ||
                (e.FirstName + " " + e.LastName).Contains(search));
        }

        if (department > 0)
        {
            q = q.Where(e => e.DepartmentId == department);
        }

        if (status is "Active" or "Inactive")
        {
            q = q.Where(e => e.EmploymentStatus == status);
        }

        var total = await q.CountAsync();

        page = PageNumber(page, total);

        var rows = await q
            .AsNoTracking()
            .Include(e => e.User)
            .Include(e => e.Department)
            .OrderBy(e => e.User.PersonnelId)
            .Skip((page - 1) * 8)
            .Take(8)
            .ToListAsync();

        var model = new TablePage
        {
            Title = "Employees",

            Subtitle = access.Role == Roles.Admin
                ? "Manage employee records and employment information."
                : "Browse employees in your assigned departments. Records are read-only.",

            FormUrl = "/Directory/Employees",

            Headers =
            [
                "Personnel ID",
                "Employee",
                "Department",
                "Date hired",
                "Status",
                "Action"
            ],

            Page = page,
            Total = total,

            Rows = rows.Select(e => new[]
            {
                Link(
                    e.User.PersonnelId,
                    $"/Directory/EmployeeDetails/{e.EmployeeId}"
                ),

                Text(e.FullName),
                Text(e.Department.Name),
                Text(e.DateHired.ToString("dd MMM yyyy")),
                Status(e.EmploymentStatus),

                Link(
                    "View",
                    $"/Directory/EmployeeDetails/{e.EmployeeId}"
                )
            }).ToList(),

            AddLabel = access.Role == Roles.Admin
                ? "Add employee"
                : null,

            AddUrl = "/Admin/EmployeeEdit"
        };

        model.Filters =
        [
            new("search", "Search", search),

            new(
                "status",
                "Status",
                status,
                Options(["Active", "Inactive"], "All statuses")
            )
        ];

        if (access.Role == Roles.Admin)
        {
            model.Filters.Add(new(
                "department",
                "Department",
                department?.ToString() ?? "",
                await DepartmentOptions()
            ));
        }

        return View("~/Views/Shared/TablePage.cshtml", model);
    }

    private async Task<List<SelectOption>> DepartmentOptions()
    {
        var departments = await db.Departments
            .OrderBy(d => d.Name)
            .ToListAsync();

        return new[]
        {
            new SelectOption("", "All departments")
        }
        .Concat(departments.Select(d =>
            new SelectOption(
                d.DepartmentId.ToString(),
                d.Name
            )))
        .ToList();
    }

    [Authorize(Roles = Roles.Manager + "," + Roles.Admin)]
    public async Task<IActionResult> EmployeeDetails(int id)
    {
        var employee = await access.Employees()
            .AsNoTracking()
            .Include(e => e.User)
            .Include(e => e.Department)
            .SingleOrDefaultAsync(e => e.EmployeeId == id);

        if (employee == null)
        {
            return Forbid();
        }

        var model = new DetailPage
        {
            Title = employee.FullName,

            Subtitle =
                $"{employee.User.PersonnelId} • " +
                $"{employee.Department.Name} • Employee",

            BackUrl = "/Directory/Employees",
            Status = employee.EmploymentStatus,

            Fields =
            [
                new("Personnel ID", employee.User.PersonnelId),
                new("Department", employee.Department.Name),
                new("First name", employee.FirstName),
                new("Last name", employee.LastName),

                new(
                    "Date hired",
                    employee.DateHired.ToString("dd MMM yyyy")
                ),

                new("Employment status", employee.EmploymentStatus)
            ],

            Links =
            [
                new(
                    "View requests",
                    "",
                    $"/Requests/Index?employee={id}"
                ),

                new(
                    "View leave balances",
                    "",
                    $"/Directory/Balances?employee={id}"
                )
            ]
        };

        if (access.Role == Roles.Admin)
        {
            model.Fields.AddRange(
            [
                new(
                    "Date of birth",
                    employee.DateOfBirth?.ToString("dd MMM yyyy")
                ),

                new("Sex", employee.Sex)
            ]);

            model.Links.Insert(0, new(
                "Edit employee",
                "",
                $"/Admin/EmployeeEdit/{id}"
            ));

            model.Actions.Add(new(
                "Delete employee",
                $"/Admin/EmployeeDelete/{id}",
                "Delete this unreferenced employee and linked account? Records with history cannot be deleted.",
                "danger"
            ));

            model.Notes.Add(new(
                "History protection",
                "Deactivate referenced employee profiles instead of deleting them."
            ));
        }
        else
        {
            model.Notes.Add(new(
                "Read only",
                "Employee records are maintained by administrators."
            ));
        }

        return View("~/Views/Shared/DetailPage.cshtml", model);
    }

    public async Task<IActionResult> Balances(
        string? search,
        int? department,
        int? type,
        int? year,
        int? employee,
        int page = 1)
    {
        var selectedYear = year is >= 1900 and <= 2100
            ? year.Value
            : Rules.ManilaNow.Year;

        search = Query(search);

        var q = access.Balances()
            .Where(b => b.LeaveYear == selectedYear);

        if (type > 0)
        {
            q = q.Where(b => b.LeaveTypeId == type);
        }

        if (access.Role == Roles.Admin && department > 0)
        {
            q = q.Where(b =>
                b.Employee.DepartmentId == department);
        }

        if (access.Role != Roles.Employee && employee > 0)
        {
            q = q.Where(b => b.EmployeeId == employee);
        }

        if (access.Role != Roles.Employee && search != "")
        {
            q = q.Where(b =>
                b.Employee.User.PersonnelId.Contains(search) ||
                (b.Employee.FirstName + " " +
                 b.Employee.LastName).Contains(search));
        }

        var all = await q
            .AsNoTracking()
            .Include(b => b.Employee)
                .ThenInclude(e => e.User)
            .Include(b => b.Employee)
                .ThenInclude(e => e.Department)
            .Include(b => b.LeaveType)
            .OrderBy(b => b.Employee.User.PersonnelId)
            .ThenBy(b => b.LeaveType.Name)
            .ToListAsync();

        page = PageNumber(page, all.Count);

        var own = access.Role == Roles.Employee;

        var model = new TablePage
        {
            Title = own
                ? "Leave balance"
                : "Leave balances",

            Subtitle = own
                ? "View your annual leave entitlement, usage and remaining days."
                : access.Role == Roles.Admin
                    ? "Automatic annual entitlements; add, edit or delete unused balances. Changes are audited."
                    : "View department leave balances. Read-only.",

            FormUrl = "/Directory/Balances",

            Headers = own
                ?
                [
                    "Leave type",
                    "Entitlement",
                    "Adjustments",
                    "Used",
                    "Remaining",
                    "Action"
                ]
                :
                [
                    "ID",
                    "Employee",
                    "Dept.",
                    "Leave type",
                    "Year",
                    "Entitled",
                    "Adj.",
                    "Used",
                    "Remain",
                    "Action"
                ],

            Total = all.Count,
            Page = page,

            AddLabel = access.Role == Roles.Admin
                ? "Add entitlement"
                : null,

            AddUrl = "/Admin/BalanceEdit"
        };

        foreach (var balance in all.Skip((page - 1) * 8).Take(8))
        {
            if (own)
            {
                model.Rows.Add(
                [
                    Text(balance.LeaveType.Name),
                    Text(balance.EntitlementDays.ToString("0.##")),
                    Text(balance.AdjustmentDays.ToString("0.##")),
                    Text(balance.UsedDays.ToString("0.##")),
                    Text(balance.Remaining.ToString("0.##")),

                    Link(
                        "View",
                        $"/Directory/BalanceDetails/{balance.LeaveBalanceId}"
                    )
                ]);
            }
            else
            {
                model.Rows.Add(
                [
                    Text(balance.Employee.User.PersonnelId),
                    Text(balance.Employee.FullName),
                    Text(balance.Employee.Department.Name),
                    Text(balance.LeaveType.Name),
                    Text(balance.LeaveYear.ToString()),
                    Text(balance.EntitlementDays.ToString("0.##")),
                    Text(balance.AdjustmentDays.ToString("0.##")),
                    Text(balance.UsedDays.ToString("0.##")),
                    Text(balance.Remaining.ToString("0.##")),

                    Link(
                        "View",
                        $"/Directory/BalanceDetails/{balance.LeaveBalanceId}"
                    )
                ]);
            }
        }

        var types = await db.LeaveTypes
            .OrderBy(t => t.Name)
            .ToListAsync();

        var typeOptions = new[]
        {
            new SelectOption("", "All types")
        }
        .Concat(types.Select(t =>
            new SelectOption(
                t.LeaveTypeId.ToString(),
                t.Name
            )))
        .ToList();

        model.Filters =
        [
            new(
                "year",
                "Leave year",
                selectedYear.ToString(),
                null,
                "number"
            ),

            new(
                "type",
                "Leave type",
                type?.ToString() ?? "",
                typeOptions
            )
        ];

        if (!own)
        {
            model.Filters.Insert(0, new(
                "search",
                "Search",
                search
            ));
        }

        if (access.Role == Roles.Admin)
        {
            model.Filters.Add(new(
                "department",
                "Department",
                department?.ToString() ?? "",
                await DepartmentOptions()
            ));
        }

        if (employee.HasValue)
        {
            model.Filters.Add(new(
                "employee",
                "",
                employee.ToString()!,
                null,
                "hidden"
            ));
        }

        var result = new BalancePage
        {
            Table = model,
            Year = selectedYear
        };

        if (own)
        {
            var pending = await access.Requests()
                .Where(r =>
                    r.Status == States.Pending &&
                    r.Leave != null &&
                    r.Leave.StartDate.Year == selectedYear &&
                    r.Leave.LeaveType.IsBalanceLimited &&
                    (!type.HasValue || r.Leave.LeaveTypeId == type))
                .SumAsync(r => (decimal?)r.Leave!.ChargeableDays)
                ?? 0;

            result.Metrics =
            [
                new(
                    "Entitled",
                    $"{all.Sum(b => b.EntitlementDays):0.##} days",
                    "Selected balance types"
                ),

                new(
                    "Used",
                    $"{all.Sum(b => b.UsedDays):0.##} days",
                    "Approved leave only"
                ),

                new(
                    "Remaining",
                    $"{all.Sum(b => b.Remaining):0.##} days",
                    "Available balance"
                ),

                new(
                    "Pending",
                    $"{pending:0.##} days",
                    "Not deducted yet"
                )
            ];
        }

        return View(result);
    }

    public async Task<IActionResult> BalanceDetails(int id)
    {
        var balance = await access.Balances()
            .AsNoTracking()
            .Include(b => b.Employee)
                .ThenInclude(e => e.User)
            .Include(b => b.Employee)
                .ThenInclude(e => e.Department)
            .Include(b => b.LeaveType)
            .SingleOrDefaultAsync(b => b.LeaveBalanceId == id);

        if (balance == null)
        {
            return Forbid();
        }

        var model = new DetailPage
        {
            Title = "Leave balance details",

            Subtitle =
                $"{balance.Employee.User.PersonnelId} • " +
                $"{balance.LeaveType.Name} • " +
                $"{balance.LeaveYear}",

            BackUrl = "/Directory/Balances",

            Fields =
            [
                new("Employee", balance.Employee.FullName),
                new("Department", balance.Employee.Department.Name),
                new("Leave type", balance.LeaveType.Name),
                new("Leave year", balance.LeaveYear.ToString()),

                new(
                    "Entitled",
                    $"{balance.EntitlementDays:0.##} days"
                ),

                new(
                    "Adjustments",
                    $"{balance.AdjustmentDays:0.##} days"
                ),

                new(
                    "Approved used",
                    $"{balance.UsedDays:0.##} days"
                ),

                new(
                    "Remaining",
                    $"{balance.Remaining:0.##} days"
                )
            ],

            Notes =
            [
                new(
                    "Balance calculation",
                    "Remaining = entitlement + adjustments − approved days. Pending requests are not deducted."
                )
            ]
        };

        if (access.Role == Roles.Admin)
        {
            model.Links.Add(new(
                "Edit balance",
                "",
                $"/Admin/BalanceEdit/{id}"
            ));
            model.Actions.Add(new(
                "Delete balance",
                $"/Admin/BalanceDelete/{id}?version={balance.Version}",
                "Delete this unused leave balance? It will not be automatically recreated for this year.",
                "danger"
            ));
        }

        return View("~/Views/Shared/DetailPage.cshtml", model);
    }
}