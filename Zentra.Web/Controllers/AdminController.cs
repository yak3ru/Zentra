using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;
using Zentra.Web.Services;
using Zentra.Web.ViewModels;
using System.Globalization;

namespace Zentra.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController(ApplicationDbContext db, AdminService service) : PortalController
{
    private IActionResult Form(FormPage m) => View("~/Views/Shared/FormPage.cshtml", m);

    private IActionResult Detail(DetailPage m) => View("~/Views/Shared/DetailPage.cshtml", m);

    private IActionResult Table(TablePage m) => View("~/Views/Shared/TablePage.cshtml", m);

    private static FormField Hidden(string name, int value) => new(name, "", value.ToString(), "hidden");

    private static FormField Bool(string name, string label, bool value) => new(name, label, value ? "true" : "false", "select", true, Options:
    [
        new("true", "Yes"),
        new("false", "No")
    ]);

    private static string Num(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static FormPage MakeForm(string title, string subtitle, string post, string back, string submit = "Save changes") => new()
    {
        Title = title,
        Subtitle = subtitle,
        PostUrl = post,
        BackUrl = back,
        Submit = submit
    };

    private async Task<IActionResult> Save<T>(T f, Func<T, Task<int>> write, Func<T, Task<IActionResult>> render, string success, Func<int, string> destination)
    {
        if (ModelState.IsValid) try
        {
            var id = await write(f);
            TempData["Success"] = success;
            return Redirect(destination(id));
        }
        catch (Exception e) when (e is RuleException or AccessException or DbUpdateException or System.Data.Common.DbException)
        {
            if (!AddFailure(e)) return Forbid();
        }
        return await render(f);
    }

    private async Task<IActionResult> Delete(int id, Func<int, Task<int>> remove, string list, string details)
    {
        if (!ModelState.IsValid || id <= 0)
        {
            TempData["Error"] = "Invalid record ID. Reload and try again.";
            return Redirect(list);
        }

        try
        {
            await remove(id);
            TempData["Success"] = "Unreferenced record deleted.";
            return Redirect(list);
        }
        catch (Exception ex) when (ex is RuleException or AccessException or DbUpdateException or System.Data.Common.DbException)
        {
            return ProblemResult(ex, details);
        }
    }

    [HttpGet]
    public async Task<IActionResult> EmployeeEdit(int id = 0)
    {
        if (id == 0) return await EmployeeEditor(new()
        {
            DateHired = Rules.LocalNow.ToString("yyyy-MM-dd")
        });
        var e = await db.Employees.AsNoTracking().Include(e => e.User).SingleOrDefaultAsync(e => e.EmployeeId == id);
        return e == null ? NotFound() : await EmployeeEditor(new()
        {
            Id = id,
            FirstName = e.FirstName,
            LastName = e.LastName,
            DepartmentId = e.DepartmentId,
            DateHired = e.DateHired.ToString("yyyy-MM-dd"),
            DateOfBirth = e.DateOfBirth?.ToString("yyyy-MM-dd"),
            Sex = e.Sex,
            IsActive = e.EmploymentStatus == "Active"
        });
    }

    private async Task<IActionResult> EmployeeEditor(EmployeeForm f)
    {
        var personnelId = f.Id == 0 ? "Assigned on save" : await db.Employees.AsNoTracking()
            .Where(e => e.EmployeeId == f.Id).Select(e => e.User.PersonnelId).SingleOrDefaultAsync();
        if (personnelId == null) return NotFound();
        var departments = await db.Departments.OrderBy(d => d.Name).ToListAsync();
        var m = MakeForm(
            f.Id == 0 ? "Add employee" : "Edit employee",
            f.Id == 0 ? "Create an employee profile and linked account." : "Update employment information.",
            "/Admin/EmployeeSave",
            f.Id == 0 ? "/Directory/Employees" : $"/Directory/EmployeeDetails/{f.Id}",
            f.Id == 0 ? "Create employee" : "Save changes"
        );
        m.Fields =
        [
            Hidden("Id", f.Id),
            new("GeneratedPersonnelId", "Personnel ID", personnelId, "readonly",
                Hint: f.Id == 0 ? "Automatically assigned when saved (EMP001, EMP002, and so on)." : null),
            new("DepartmentId", "Department", f.DepartmentId.ToString(), "select", true, Options: new[]
            {
                new SelectOption("", "Select department")
            }.Concat(departments.Select(d => new SelectOption(d.DepartmentId.ToString(), d.Name + (d.IsActive ? "" : " (inactive)")))).ToList()),
            new("FirstName", "First name", f.FirstName, Required: true, MaxLength: 80),
            new("LastName", "Last name", f.LastName, Required: true, MaxLength: 80),
            new("DateHired", "Date hired", f.DateHired, "date", true, Max: Rules.LocalNow.ToString("yyyy-MM-dd")),
            new("IsActive", "Employment status", f.IsActive ? "true" : "false", "select", true, Options:
            [
                new("true", "Active"),
                new("false", "Inactive")
            ]),
            new("DateOfBirth", "Date of birth (optional)", f.DateOfBirth, "date"),
            new("Sex", "Sex (optional)", f.Sex, MaxLength: 30)
        ];
        m.Notes =
        [
            new("Account linkage", "Each employee has one assigned login. Account and profile are created together."),
            new("Temporary credentials", "New employees receive #Zentra followed by their assigned personnel ID as their temporary password. First sign-in requires a password change."),
            new("Privacy", "Optional personal details are not required for request review."),
            new("History protection", "Deactivate referenced employees rather than deleting their requests.")
        ];
        m.Confirm = f.Id == 0 ? "Create this employee and linked login?" : "Save this employee's changes? Existing sessions may be revoked.";
        return Form(m);
    }

    [HttpPost]
    public Task<IActionResult> EmployeeSave(EmployeeForm f) => Save(f, service.SaveEmployee, EmployeeEditor, "Employee saved.", id => $"/Directory/EmployeeDetails/{id}");

    [HttpPost]
    public Task<IActionResult> EmployeeDelete(int id) => Delete(id, service.DeleteEmployee, "/Directory/Employees", $"/Directory/EmployeeDetails/{id}");

    public async Task<IActionResult> Accounts(string? search, string? role, string? status, int page = 1)
    {
        search = Query(search);
        role = Query(role);
        status = Query(status);
        var q = db.Users.AsNoTracking();
        if (search != "") q = q.Where(u => u.PersonnelId.Contains(search) || u.DisplayName.Contains(search));
        if (Roles.All.Contains(role)) q = q.Where(u => u.Role == role);
        if (status is "Active" or "Inactive") q = q.Where(u => u.IsActive == (status == "Active"));
        var count = await q.CountAsync();
        page = PageNumber(page, count);
        var rows = await q.Include(u => u.Employee).ThenInclude(e => e!.Department).OrderBy(u => u.PersonnelId).Skip((page - 1) * 8).Take(8).ToListAsync();
        var depts = await db.Departments.AsNoTracking().ToListAsync();
        return Table(new()
        {
            Title = "Accounts",
            Subtitle = "Manage assigned IDs, roles, account access and password resets.",
            AddLabel = "Create account",
            AddUrl = "/Admin/AccountEdit",
            FormUrl = "/Admin/Accounts",
            Filters =
            [
                new("search", "Search", search),
                new("role", "Role", role, Options(Roles.All, "All roles")),
                new("status", "Status", status, Options(
                [
                    "Active",
                    "Inactive"
                ], "All statuses"))
            ],
            Headers =
            [
                "Personnel ID",
                "Display name",
                "Role",
                "Scope",
                "Status",
                "Action"
            ],
            Page = page,
            Total = count,
            Rows = rows.Select(u => new[]
            {
                Link(u.PersonnelId, $"/Admin/AccountDetails/{u.UserId}"),
                Text(u.DisplayName),
                Text(u.Role),
                Text(u.Role == Roles.Admin ? "Organization" : u.Role == Roles.Manager ? string.Join(", ", depts.Where(d => d.ManagerUserId == u.UserId && d.IsActive).Select(d => d.Name)) : u.Employee?.Department.Name),
                Status(Active(u.IsActive)),
                Link("View", $"/Admin/AccountDetails/{u.UserId}")
            }).ToList()
        });
    }

    public async Task<IActionResult> AccountDetails(int id)
    {
        var u = await db.Users.AsNoTracking().Include(u => u.Employee).SingleOrDefaultAsync(u => u.UserId == id);
        if (u == null) return NotFound();
        var depts = await db.Departments.Where(d => d.ManagerUserId == id).Select(d => d.Name).ToListAsync();
        var m = new DetailPage
        {
            Title = u.DisplayName,
            Subtitle = $"{u.PersonnelId} • {u.Role}",
            BackUrl = "/Admin/Accounts",
            Status = Active(u.IsActive),
            Fields =
            [
                new("Personnel ID", u.PersonnelId),
                new("Display name", u.DisplayName),
                new("Role", u.Role),
                new("Account status", Active(u.IsActive)),
                new("Password change required", u.MustChangePassword ? "Yes" : "No"),
                new("Created", Rules.Local(u.CreatedAtUtc)),
                new("Assigned departments", string.Join(", ", depts)),
                new("Lockout until", u.LockoutUntilUtc.HasValue ? Rules.Local(u.LockoutUntilUtc.Value) : "Not locked")
            ],
            Links =
            [
                new("Edit account", "", $"/Admin/AccountEdit/{id}"),
                new("Reset password", "", $"/Admin/ResetPassword/{id}")
            ],
            Actions =
            [
                new("Delete account", $"/Admin/AccountDelete/{id}", "Delete this unreferenced account? This cannot be undone.", "danger")
            ],
            Notes =
            [
                new("Account security", "Passwords and password hashes are never displayed. A reset revokes all current sessions."),
                new("Role and scope", "Assign managers through Departments. Employee names are maintained through Employees. IDs are assigned automatically.")
            ]
        };
        if (u.Employee != null) m.Links.Add(new("Employee profile", "", $"/Directory/EmployeeDetails/{u.Employee.EmployeeId}"));
        return Detail(m);
    }

    [HttpGet]
    public async Task<IActionResult> AccountEdit(int id = 0)
    {
        if (id == 0) return await AccountEditor(new());
        var u = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.UserId == id);
        return u == null ? NotFound() : await AccountEditor(new()
        {
            Id = id,
            DisplayName = u.DisplayName,
            Role = u.Role,
            IsActive = u.IsActive
        });
    }

    private async Task<IActionResult> AccountEditor(AccountForm f)
    {
        var personnelId = f.Id == 0 ? "Assigned on save" : await db.Users.AsNoTracking()
            .Where(u => u.UserId == f.Id).Select(u => u.PersonnelId).SingleOrDefaultAsync();
        if (personnelId == null) return NotFound();
        var linked = f.Id != 0 && await db.Employees.AnyAsync(e => e.UserId == f.Id);
        var roleOptions = (linked ? new[]
        {
            Roles.Employee
        } : new[]
        {
            Roles.Manager,
            Roles.Admin
        }).Select(r => new SelectOption(r, r)).ToList();
        var m = MakeForm(
            f.Id == 0 ? "Create account" : "Edit account",
            "Create or maintain assigned access for authorized personnel.",
            "/Admin/AccountSave",
            f.Id == 0 ? "/Admin/Accounts" : $"/Admin/AccountDetails/{f.Id}",
            f.Id == 0 ? "Create account" : "Save changes"
        );
        m.Fields =
        [
            Hidden("Id", f.Id),
            new("GeneratedPersonnelId", "Personnel ID", personnelId, "readonly",
                Hint: f.Id == 0 ? "Automatically assigned according to the selected role." : "Changing the role assigns a new ID and temporary password."),
            new("DisplayName", "Display name", f.DisplayName, Required: true, MaxLength: 160),
            new("Role", "Role", f.Role, "select", true, Options: roleOptions),
            new("IsActive", "Account status", f.IsActive ? "true" : "false", "select", true, Options:
            [
                new("true", "Active"),
                new("false", "Inactive")
            ])
        ];
        m.Notes =
        [
            new("Assigned ID", "IDs are generated by role. Create employee logins through Employee management. Manager and Admin accounts use a directory display name."),
            new("Role verification", "Permissions come from the database. Manager scope is assigned separately in Departments."),
            new("Temporary credentials", "New accounts and role changes use #Zentra followed by the assigned personnel ID. The user must change this temporary password at next sign-in.")
        ];
        m.Confirm = "Save this account? A role change assigns a new personnel ID and temporary password. Access changes revoke affected sessions.";
        return Form(m);
    }

    [HttpPost]
    public Task<IActionResult> AccountSave(AccountForm f) => Save(f, service.SaveAccount, AccountEditor, "Account saved.", id => $"/Admin/AccountDetails/{id}");

    [HttpPost]
    public Task<IActionResult> AccountDelete(int id) => Delete(id, service.DeleteAccount, "/Admin/Accounts", $"/Admin/AccountDetails/{id}");

    [HttpGet]
    public Task<IActionResult> ResetPassword(int id) => ResetEditor(new()
    {
        Id = id
    });

    private async Task<IActionResult> ResetEditor(ResetForm f)
    {
        var u = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.UserId == f.Id);
        if (u == null) return NotFound();
        var m = MakeForm(
            "Reset password",
            $"{u.PersonnelId} • {u.DisplayName}",
            "/Admin/ResetSave",
            $"/Admin/AccountDetails/{f.Id}",
            "Reset password"
        );
        m.Fields =
        [
            Hidden("Id", f.Id)
        ];
        m.Confirm = "Reset to the personnel ID-based temporary password and revoke all existing sessions?";
        m.Notes =
        [
            new("Password reset", "The temporary password is #Zentra followed by the account personnel ID. The account holder must change it at next sign-in.")
        ];
        return Form(m);
    }

    [HttpPost]
    public Task<IActionResult> ResetSave(ResetForm f) => Save(f, service.ResetPassword, ResetEditor, "Temporary password assigned. Existing sessions revoked.", id => $"/Admin/AccountDetails/{id}");

    public async Task<IActionResult> Departments(string? search, string? status, int page = 1)
    {
        search = Query(search);
        status = Query(status);
        var q = db.Departments.AsNoTracking();
        if (search != "") q = q.Where(d => d.Name.Contains(search));
        if (status is "Active" or "Inactive") q = q.Where(d => d.IsActive == (status == "Active"));
        var count = await q.CountAsync();
        page = PageNumber(page, count);
        var rows = await q.Include(d => d.Manager).Include(d => d.Employees).OrderBy(d => d.Name).Skip((page - 1) * 8).Take(8).ToListAsync();
        return Table(new()
        {
            Title = "Departments",
            Subtitle = "Maintain departments and their assigned active managers.",
            AddLabel = "Add department",
            AddUrl = "/Admin/DepartmentEdit",
            FormUrl = "/Admin/Departments",
            Filters =
            [
                new("search", "Search", search),
                new("status", "Status", status, Options(
                [
                    "Active",
                    "Inactive"
                ], "All statuses"))
            ],
            Headers =
            [
                "Department",
                "Name",
                "Assigned manager",
                "Employees",
                "Status",
                "Action"
            ],
            Page = page,
            Total = count,
            Rows = rows.Select(d => new[]
            {
                Link($"DPT{d.DepartmentId:D3}", $"/Admin/DepartmentDetails/{d.DepartmentId}"),
                Text(d.Name),
                Text(d.Manager == null ? "Unassigned" : $"{d.Manager.DisplayName} ({d.Manager.PersonnelId})"),
                Text(d.Employees.Count.ToString()),
                Status(Active(d.IsActive)),
                Link("View", $"/Admin/DepartmentDetails/{d.DepartmentId}")
            }).ToList()
        });
    }

    public async Task<IActionResult> DepartmentDetails(int id)
    {
        var d = await db.Departments.AsNoTracking().Include(d => d.Manager).Include(d => d.Employees).SingleOrDefaultAsync(d => d.DepartmentId == id);
        if (d == null) return NotFound();
        return Detail(new()
        {
            Title = d.Name,
            Subtitle = $"DPT{d.DepartmentId:D3} • Department",
            BackUrl = "/Admin/Departments",
            Status = Active(d.IsActive),
            Fields =
            [
                new("Department name", d.Name),
                new("Assigned manager", d.Manager?.DisplayName ?? "Unassigned"),
                new("Manager ID", d.Manager?.PersonnelId),
                new("Employees", d.Employees.Count.ToString()),
                new("Status", Active(d.IsActive))
            ],
            Links =
            [
                new("Edit / assign manager", "", $"/Admin/DepartmentEdit/{id}"),
                new("View employees", "", $"/Directory/Employees?department={id}"),
                new("View requests", "", $"/Requests/Index?department={id}")
            ],
            Actions =
            [
                new("Delete department", $"/Admin/DepartmentDelete/{id}", "Delete this unreferenced department?", "danger")
            ],
            Notes =
            [
                new("Scope changes", "Reassigning a manager immediately changes their access to department requests.")
            ]
        });
    }

    [HttpGet]
    public async Task<IActionResult> DepartmentEdit(int id = 0)
    {
        if (id == 0) return await DepartmentEditor(new());
        var d = await db.Departments.FindAsync(id);
        return d == null ? NotFound() : await DepartmentEditor(new()
        {
            Id = id,
            Name = d.Name,
            ManagerUserId = d.ManagerUserId,
            IsActive = d.IsActive
        });
    }

    private async Task<IActionResult> DepartmentEditor(DepartmentForm f)
    {
        var managers = await db.Users.Where(u => u.Role == Roles.Manager && u.IsActive).OrderBy(u => u.DisplayName).ToListAsync();
        var m = MakeForm(
            f.Id == 0 ? "Add department" : "Edit department",
            "Maintain department and review assignment.",
            "/Admin/DepartmentSave",
            f.Id == 0 ? "/Admin/Departments" : $"/Admin/DepartmentDetails/{f.Id}"
        );
        m.Fields =
        [
            Hidden("Id", f.Id),
            new("Name", "Department name", f.Name, Required: true, MaxLength: 100),
            new("ManagerUserId", "Assigned manager", f.ManagerUserId?.ToString() ?? "", "select", Options: new[]
            {
                new SelectOption("", "Unassigned")
            }.Concat(managers.Select(u => new SelectOption(u.UserId.ToString(), $"{u.DisplayName} ({u.PersonnelId})"))).ToList()),
            Bool("IsActive", "Active", f.IsActive)
        ];
        m.Notes =
        [
            new("Manager assignment", "Only active Manager accounts may be assigned. Administrators can review requests from departments without an assigned manager."),
            new("Deletion", "Employees must be moved before department deletion.")
        ];
        m.Confirm = "Save department and manager assignment?";
        return Form(m);
    }

    [HttpPost]
    public Task<IActionResult> DepartmentSave(DepartmentForm f) => Save(f, service.SaveDepartment, DepartmentEditor, "Department saved.", id => $"/Admin/DepartmentDetails/{id}");

    [HttpPost]
    public Task<IActionResult> DepartmentDelete(int id) => Delete(id, service.DeleteDepartment, "/Admin/Departments", $"/Admin/DepartmentDetails/{id}");

    public async Task<IActionResult> LeaveTypes(string? search, string? status, string? limited, int page = 1)
    {
        search = Query(search);
        status = Query(status);
        limited = Query(limited);
        var q = db.LeaveTypes.AsNoTracking();
        if (search != "") q = q.Where(t => t.Name.Contains(search));
        if (status is "Active" or "Inactive") q = q.Where(t => t.IsActive == (status == "Active"));
        if (limited is "Yes" or "No") q = q.Where(t => t.IsBalanceLimited == (limited == "Yes"));
        var count = await q.CountAsync();
        page = PageNumber(page, count);
        var rows = await q.OrderBy(t => t.LeaveTypeId).Skip((page - 1) * 8).Take(8).ToListAsync();
        return Table(new()
        {
            Title = "Leave types",
            Subtitle = "Configure leave categories and whether they consume a balance.",
            AddLabel = "Add leave type",
            AddUrl = "/Admin/LeaveTypeEdit",
            FormUrl = "/Admin/LeaveTypes",
            Filters =
            [
                new("search", "Search", search),
                new("limited", "Balance-limited", limited, Options(
                [
                    "Yes",
                    "No"
                ], "All types")),
                new("status", "Status", status, Options(
                [
                    "Active",
                    "Inactive"
                ], "All statuses"))
            ],
            Headers =
            [
                "Type ID",
                "Leave type",
                "Description",
                "Balance-limited",
                "Status",
                "Action"
            ],
            Page = page,
            Total = count,
            Rows = rows.Select(t => new[]
            {
                Link($"LT{t.LeaveTypeId:D3}", $"/Admin/LeaveTypeDetails/{t.LeaveTypeId}"),
                Text(t.Name),
                Text(t.Description),
                Text(t.IsBalanceLimited ? "Yes" : "No"),
                Status(Active(t.IsActive)),
                Link("View", $"/Admin/LeaveTypeDetails/{t.LeaveTypeId}")
            }).ToList()
        });
    }

    public async Task<IActionResult> LeaveTypeDetails(int id)
    {
        var t = await db.LeaveTypes.FindAsync(id);
        if (t == null) return NotFound();
        return Detail(new()
        {
            Title = t.Name,
            Subtitle = $"LT{t.LeaveTypeId:D3} • Leave type",
            BackUrl = "/Admin/LeaveTypes",
            Status = Active(t.IsActive),
            Fields =
            [
                new("Name", t.Name),
                new("Description", t.Description),
                new("Balance-limited", t.IsBalanceLimited ? "Yes" : "No"),
                new("Status", Active(t.IsActive))
            ],
            Links =
            [
                new("Edit leave type", "", $"/Admin/LeaveTypeEdit/{id}")
            ],
            Actions =
            [
                new("Delete leave type", $"/Admin/LeaveTypeDelete/{id}", "Delete this unreferenced leave type?", "danger")
            ],
            Notes =
            [
                new("History protection", "Balance policy is immutable once referenced. Inactive types are not available for new requests.")
            ]
        });
    }

    [HttpGet]
    public async Task<IActionResult> LeaveTypeEdit(int id = 0)
    {
        if (id == 0) return await LeaveTypeEditor(new());
        var t = await db.LeaveTypes.FindAsync(id);
        return t == null ? NotFound() : await LeaveTypeEditor(new()
        {
            Id = id,
            Name = t.Name,
            Description = t.Description,
            IsActive = t.IsActive,
            IsBalanceLimited = t.IsBalanceLimited
        });
    }

    private Task<IActionResult> LeaveTypeEditor(LeaveTypeForm f)
    {
        var m = MakeForm(
            f.Id == 0 ? "Add leave type" : "Edit leave type",
            "Configure the leave category.",
            "/Admin/LeaveTypeSave",
            f.Id == 0 ? "/Admin/LeaveTypes" : $"/Admin/LeaveTypeDetails/{f.Id}"
        );
        m.Fields =
        [
            Hidden("Id", f.Id),
            new("Name", "Leave type name", f.Name, Required: true, MaxLength: 80),
            new("Description", "Description", f.Description, "textarea", MaxLength: 255),
            Bool("IsBalanceLimited", "Balance-limited", f.IsBalanceLimited),
            Bool("IsActive", "Active", f.IsActive)
        ];
        m.Notes =
        [
            new("Balance policy", "Active balance-limited types automatically receive annual entitlements for active employees; non-limited types do not deduct days.")
        ];
        m.Confirm = "Save leave type?";
        return Task.FromResult(Form(m));
    }

    [HttpPost]
    public Task<IActionResult> LeaveTypeSave(LeaveTypeForm f) => Save(f, service.SaveLeaveType, LeaveTypeEditor, "Leave type saved.", id => $"/Admin/LeaveTypeDetails/{id}");

    [HttpPost]
    public Task<IActionResult> LeaveTypeDelete(int id) => Delete(id, service.DeleteLeaveType, "/Admin/LeaveTypes", $"/Admin/LeaveTypeDetails/{id}");

    [HttpGet]
    public async Task<IActionResult> BalanceEdit(int id = 0)
    {
        if (id == 0) return await BalanceEditor(new()
        {
            LeaveYear = Rules.LocalNow.Year
        });
        var b = await db.LeaveBalances.FindAsync(id);
        return b == null ? NotFound() : await BalanceEditor(new()
        {
            Id = id,
            Version = b.Version,
            EntitlementDays = b.EntitlementDays
        });
    }

    private async Task<IActionResult> BalanceEditor(BalanceForm f)
    {
        var m = MakeForm(
            f.Id == 0 ? "Add entitlement" : "Edit leave balance",
            "Maintain annual leave entitlements and auditable adjustments.",
            "/Admin/BalanceSave",
            f.Id == 0 ? "/Directory/Balances" : $"/Directory/BalanceDetails/{f.Id}",
            f.Id == 0 ? "Add entitlement" : "Save changes"
        );
        m.Fields =
        [
            Hidden("Id", f.Id),
            Hidden("Version", f.Version)
        ];
        if (f.Id == 0)
        {
            var es = await db.Employees.Include(e => e.User).Where(e => e.EmploymentStatus == "Active").OrderBy(e => e.User.PersonnelId).ToListAsync();
            var ts = await db.LeaveTypes.Where(t => t.IsActive && t.IsBalanceLimited).ToListAsync();
            m.Fields.AddRange(
            [
                new("EmployeeId", "Employee", f.EmployeeId.ToString(), "select", true, Options: new[]
                {
                    new SelectOption("", "Select employee")
                }.Concat(es.Select(e => new SelectOption(e.EmployeeId.ToString(), $"{e.User.PersonnelId} • {e.FullName}"))).ToList()),
                new("LeaveTypeId", "Leave type", f.LeaveTypeId.ToString(), "select", true, Options: new[]
                {
                    new SelectOption("", "Select leave type")
                }.Concat(ts.Select(t => new SelectOption(t.LeaveTypeId.ToString(), t.Name))).ToList()),
                new("LeaveYear", "Year", f.LeaveYear.ToString(), "number", true, Min: "1900", Max: "2100"),
                new("EntitlementDays", "Entitlement days", Num(f.EntitlementDays), "number", true, Min: "0", Max: "9999.99", Step: "0.01")
            ]);
        }
        else
        {
            var b = await db.LeaveBalances
                .AsNoTracking()
                .Include(b => b.Employee)
                .ThenInclude(e => e.User)
                .Include(b => b.LeaveType)
                .SingleOrDefaultAsync(b => b.LeaveBalanceId == f.Id);
            if (b == null) return NotFound();
            m.Subtitle = $"{b.Employee.User.PersonnelId} • {b.LeaveType.Name} • {b.LeaveYear}";
            m.Fields.AddRange(
            [
                new("EmployeeId", "", b.EmployeeId.ToString(), "hidden"),
                new("LeaveTypeId", "", b.LeaveTypeId.ToString(), "hidden"),
                new("LeaveYear", "", b.LeaveYear.ToString(), "hidden"),
                new("CurrentRemaining", "Current remaining (read-only)", Num(b.Remaining), "readonly"),
                new("CurrentEntitlement", "Current entitlement (read-only)", Num(b.EntitlementDays), "readonly"),
                new("EntitlementDays", "Annual entitlement days", Num(f.EntitlementDays), "number", true, Min: "0", Max: "9999.99", Step: "0.01"),
                new("AdjustmentDays", "Additional adjustment (+/− days)", Num(f.AdjustmentDays), "number", true, Min: "-9999.99", Max: "9999.99", Step: "0.01"),
                new("ProjectedRemaining", "Projected remaining (read-only)", Num(b.Remaining + f.EntitlementDays - b.EntitlementDays + f.AdjustmentDays), "readonly"),
                new("Reason", "Reason", f.Reason, "textarea", true, 500)
            ]);
        }
        m.Notes =
        [
            new("Unique annual record", "One record per employee, type and year."),
            new("Calculation", "Remaining = entitlement + adjustments − approved used days."),
            new("Integrity", "Used days cannot be edited. Entitlement changes and adjustments require a reason and cannot produce a negative balance.")
        ];
        m.Confirm = f.Id == 0 ? "Create this annual entitlement?" : "Confirm this balance change? The change will be audited.";
        return Form(m);
    }

    [HttpPost]
    public Task<IActionResult> BalanceSave(BalanceForm f) => Save(f, service.SaveBalance, BalanceEditor, "Leave balance saved.", id => $"/Directory/BalanceDetails/{id}");

    [HttpPost]
    public async Task<IActionResult> BalanceDelete(int id, int version)
    {
        if (!ModelState.IsValid || id <= 0 || version <= 0)
        {
            TempData["Error"] = "Invalid balance details. Reload and try again.";
            return Redirect("/Directory/Balances");
        }

        try
        {
            await service.DeleteBalance(id, version);
            TempData["Success"] = "Leave balance deleted. It will not be automatically recreated for that year.";
            return Redirect("/Directory/Balances");
        }
        catch (Exception ex) when (ex is RuleException or AccessException or DbUpdateException or System.Data.Common.DbException)
        {
            return ProblemResult(ex, $"/Directory/BalanceDetails/{id}");
        }
    }

    public async Task<IActionResult> Audit(string? search, int page = 1)
    {
        search = Query(search);
        var q = db.AuditRecords.AsNoTracking();
        if (search != "") q = q.Where(a => a.Action.Contains(search) || a.Target.Contains(search) || a.Actor.PersonnelId.Contains(search));
        var count = await q.CountAsync();
        page = PageNumber(page, count);
        var rows = await q.Include(a => a.Actor).OrderByDescending(a => a.OccurredAtUtc).Skip((page - 1) * 8).Take(8).ToListAsync();
        return Table(new()
        {
            Title = "Audit records",
            Subtitle = "Immutable administrative activity and balance adjustment history.",
            FormUrl = "/Admin/Audit",
            Filters =
            [
                new("search", "Search", search)
            ],
            Headers =
            [
                "Audit ID",
                "Event",
                "Target",
                "Actor",
                "Occurred (local)",
                "Action"
            ],
            Page = page,
            Total = count,
            Rows = rows.Select(a => new[]
            {
                Link($"AUD-{a.AuditRecordId:D3}", $"/Admin/AuditDetails/{a.AuditRecordId}"),
                Text(a.Action),
                Text(a.Target),
                Text(a.Actor.PersonnelId),
                Text(Rules.Local(a.OccurredAtUtc)),
                Link("View", $"/Admin/AuditDetails/{a.AuditRecordId}")
            }).ToList()
        });
    }

    public async Task<IActionResult> AuditDetails(int id)
    {
        var a = await db.AuditRecords.AsNoTracking().Include(a => a.Actor).SingleOrDefaultAsync(a => a.AuditRecordId == id);
        if (a == null) return NotFound();
        return Detail(new()
        {
            Title = $"AUD-{a.AuditRecordId:D3} / {a.Action}",
            Subtitle = "Read only",
            BackUrl = "/Admin/Audit",
            Fields =
            [
                new("Target", a.Target),
                new("Actor", a.Actor.PersonnelId),
                new("Event", a.Action),
                new("Occurred (local)", Rules.Local(a.OccurredAtUtc)),
                new("Details", a.Detail)
            ],
            Notes =
            [
                new("Audit integrity", "Audit records cannot be edited or deleted through this interface.")
            ]
        });
    }
}
