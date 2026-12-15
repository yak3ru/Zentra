
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;
using Zentra.Web.ViewModels;

namespace Zentra.Web.Services;

public class AdminService(
    ApplicationDbContext db,
    WriteGate gate,
    PortalAccess access,
    IPasswordHasher<User> hasher,
    LeaveBalanceProvisioner provisioner)
{
    private Task<User> Admin() =>
        gate.Actor(access.Id, access.Stamp, Roles.Admin);

    private void Audit(string action, string target, string detail) =>
        db.AuditRecords.Add(new()
        {
            ActorUserId = access.Id,
            Action = action,
            Target = target,
            Detail = detail
        });

    // Called inside WriteGate so concurrent account creations cannot allocate the same ID.
    private async Task<string> AllocatePersonnelId(string role)
    {
        string prefix = Rules.PersonnelPrefix(role);

        var current = await db.Users
            .Where(u => u.PersonnelId.StartsWith(prefix))
            .Select(u => u.PersonnelId)
            .ToListAsync();

        // Preserve IDs recorded in the audit trail, including deleted accounts.
        var historical = await db.AuditRecords
            .Where(a => a.Target.StartsWith(prefix) &&
                (a.Action == "Employee created" ||
                 a.Action == "Employee updated" ||
                 a.Action == "Employee deleted" ||
                 a.Action == "Account created" ||
                 a.Action == "Account updated" ||
                 a.Action == "Account deleted" ||
                 a.Action == "Personnel ID retired"))
            .Select(a => a.Target)
            .Distinct()
            .ToListAsync();

        return Rules.NextPersonnelId(role, current.Concat(historical));
    }

    private void AssignTemporaryPassword(User user)
    {
        user.PasswordHash = hasher.HashPassword(
            user,
            Rules.TemporaryPassword(user.PersonnelId)
        );

        user.MustChangePassword = true;
        user.FailedLoginCount = 0;
        user.LockoutUntilUtc = null;

        Revoke(user);
    }

    private async Task<User> UserById(int id) =>
        await db.Users
            .Include(u => u.Employee)
            .SingleOrDefaultAsync(u => u.UserId == id)
        ?? throw new AccessException();

    private async Task ProtectAccount(User u, string role, bool active)
    {
        if (u.UserId == access.Id && (!active || role != Roles.Admin))
        {
            throw new RuleException(
                "You cannot disable or change the role of your own administrator account."
            );
        }

        if (u.Role == Roles.Admin &&
            u.IsActive &&
            (!active || role != Roles.Admin) &&
            !await db.Users.AnyAsync(x =>
                x.UserId != u.UserId &&
                x.Role == Roles.Admin &&
                x.IsActive))
        {
            throw new RuleException(
                "At least one active administrator is required."
            );
        }

        if ((!active || role != Roles.Manager) &&
            await db.Departments.AnyAsync(d =>
                d.ManagerUserId == u.UserId))
        {
            throw new RuleException(
                "Reassign or remove this manager from all departments first."
            );
        }

        if (u.Employee != null && role != Roles.Employee)
        {
            throw new RuleException(
                "Linked employee accounts must retain the Employee role."
            );
        }

        if (u.Employee == null && role == Roles.Employee)
        {
            throw new RuleException(
                "Create Employee accounts through Employee management."
            );
        }
    }

    private static void Revoke(User u)
    {
        u.SecurityStamp = Guid.NewGuid().ToString("N");
    }

    public Task<int> SaveEmployee(EmployeeForm f) => gate.Run(async () =>
    {
        await Admin();

        var first = Rules.Clean(f.FirstName, 80, "First name");
        var last = Rules.Clean(f.LastName, 80, "Last name");
        var hired = Rules.ParseDate(f.DateHired);

        DateTime? dob = string.IsNullOrWhiteSpace(f.DateOfBirth)
            ? null
            : Rules.ParseDate(f.DateOfBirth);

        if (hired > Rules.LocalNow.Date || dob >= hired)
        {
            throw new RuleException(
                "Hire date must not be in the future; date of birth must precede hire date."
            );
        }

        if (!await db.Departments.AnyAsync(d =>
                d.DepartmentId == f.DepartmentId &&
                (d.IsActive || !f.IsActive)))
        {
            throw new RuleException(
                "Select a valid active department."
            );
        }

        var create = f.Id == 0;

        var e = create
            ? new Employee
            {
                User = new User
                {
                    Role = Roles.Employee,
                    MustChangePassword = true
                }
            }
            : await db.Employees
                .Include(e => e.User)
                .SingleOrDefaultAsync(e => e.EmployeeId == f.Id)
                ?? throw new AccessException();

        string id = create
            ? await AllocatePersonnelId(Roles.Employee)
            : e.User.PersonnelId;

        if (create)
        {
            e.User.PersonnelId = id;
            AssignTemporaryPassword(e.User);
            db.Employees.Add(e);
        }

        if (!create &&
            (e.DepartmentId != f.DepartmentId ||
             e.User.IsActive != f.IsActive ||
             e.User.DisplayName != $"{first} {last}"))
        {
            Revoke(e.User);
        }

        // Existing pending requests follow the employee's current department,
        // per SRS current assignment rule.
        e.User.PersonnelId = id;
        e.User.DisplayName = $"{first} {last}";
        e.User.IsActive = f.IsActive;
        e.FirstName = first;
        e.LastName = last;
        e.DepartmentId = f.DepartmentId;
        e.DateHired = hired;
        e.DateOfBirth = dob;
        e.Sex = f.Sex?.Trim();
        e.EmploymentStatus = f.IsActive ? "Active" : "Inactive";

        Audit(
            create ? "Employee created" : "Employee updated",
            id,
            $"Department ID {f.DepartmentId}; status {e.EmploymentStatus}."
        );

        await db.SaveChangesAsync();

        if (f.IsActive)
        {
            await provisioner.FillMissingAsync(
                Rules.LocalNow.Year,
                e.EmployeeId
            );
        }

        return e.EmployeeId;
    });

    public Task<int> DeleteEmployee(int id) => gate.Run(async () =>
    {
        await Admin();

        var e = await db.Employees
            .Include(e => e.User)
            .SingleOrDefaultAsync(e => e.EmployeeId == id)
            ?? throw new AccessException();

        if (await db.Requests.AnyAsync(r => r.EmployeeId == id) ||
            await db.LeaveBalances.AnyAsync(b => b.EmployeeId == id) ||
            await ReferencedUser(e.UserId))
        {
            throw new RuleException(
                "Employee has referenced records. Deactivate instead to preserve history."
            );
        }

        Audit(
            "Employee deleted",
            e.User.PersonnelId,
            "Unreferenced employee and linked account removed."
        );

        db.Employees.Remove(e);
        db.Users.Remove(e.User);

        return id;
    });

    private async Task<bool> ReferencedUser(int id) =>
        await db.Departments.AnyAsync(d => d.ManagerUserId == id) ||
        await db.Requests.AnyAsync(r => r.ReviewerUserId == id) ||
        await db.RequestHistory.AnyAsync(h => h.ActorUserId == id) ||
        await db.AuditRecords.AnyAsync(a => a.ActorUserId == id);

    public Task<int> SaveAccount(AccountForm f) => gate.Run(async () =>
    {
        await Admin();

        var name = Rules.Clean(f.DisplayName, 160, "Display name");

        if (!Roles.All.Contains(f.Role))
        {
            throw new RuleException("Select a valid role.");
        }

        bool create = f.Id == 0;

        var u = create
            ? new User()
            : await UserById(f.Id);

        await ProtectAccount(u, f.Role, f.IsActive);

        if (u.Employee != null && name != u.DisplayName)
        {
            throw new RuleException(
                "Change the employee name through Employee management."
            );
        }

        if (f.IsActive &&
            u.Employee != null &&
            !await db.Departments.AnyAsync(d =>
                d.DepartmentId == u.Employee.DepartmentId &&
                d.IsActive))
        {
            throw new RuleException(
                "Employee's department must be active."
            );
        }

        bool roleChanged = !create && u.Role != f.Role;

        string key = create || roleChanged
            ? await AllocatePersonnelId(f.Role)
            : u.PersonnelId;

        if (roleChanged)
        {
            Audit(
                "Personnel ID retired",
                u.PersonnelId,
                $"Role changed from {u.Role} to {f.Role}; replacement ID {key}."
            );
        }

        if (!create &&
            (roleChanged ||
             u.IsActive != f.IsActive ||
             u.DisplayName != name))
        {
            Revoke(u);
        }

        u.PersonnelId = key;
        u.DisplayName = name;
        u.Role = f.Role;
        u.IsActive = f.IsActive;

        if (u.Employee != null)
        {
            u.Employee.EmploymentStatus = f.IsActive
                ? "Active"
                : "Inactive";
        }

        if (create || roleChanged)
        {
            AssignTemporaryPassword(u);
        }

        if (create)
        {
            db.Users.Add(u);
        }

        Audit(
            create ? "Account created" : "Account updated",
            key,
            $"Role: {u.Role}; active: {u.IsActive}."
        );

        await db.SaveChangesAsync();

        if (u.IsActive && u.Employee != null)
        {
            await provisioner.FillMissingAsync(
                Rules.LocalNow.Year,
                u.Employee.EmployeeId
            );
        }

        return u.UserId;
    });

    public Task<int> ResetPassword(ResetForm f) => gate.Run(async () =>
    {
        await Admin();

        var u = await UserById(f.Id);

        if (u.UserId == access.Id)
        {
            throw new RuleException(
                "Use Change password for your own account."
            );
        }

        AssignTemporaryPassword(u);

        Audit(
            "Password reset",
            u.PersonnelId,
            "Temporary password assigned; existing sessions revoked. No password stored in audit."
        );

        return u.UserId;
    });

    public Task<int> DeleteAccount(int id) => gate.Run(async () =>
    {
        await Admin();

        var u = await UserById(id);

        await ProtectAccount(u, u.Role, false);

        if (u.Employee != null || await ReferencedUser(id))
        {
            throw new RuleException(
                "Account has referenced records. Deactivate it instead."
            );
        }

        Audit(
            "Account deleted",
            u.PersonnelId,
            "Unreferenced login removed."
        );

        db.Users.Remove(u);

        return id;
    });

    public Task<int> SaveDepartment(DepartmentForm f) => gate.Run(async () =>
    {
        await Admin();

        var name = Rules.Clean(f.Name, 100, "Department name");

        if (await db.Departments.AnyAsync(d =>
                d.Name == name &&
                d.DepartmentId != f.Id))
        {
            throw new RuleException(
                "Department name already exists."
            );
        }

        if (f.ManagerUserId.HasValue &&
            !await db.Users.AnyAsync(u =>
                u.UserId == f.ManagerUserId &&
                u.Role == Roles.Manager &&
                u.IsActive))
        {
            throw new RuleException(
                "Select an active Manager account."
            );
        }

        if (!f.IsActive &&
            await db.Employees.AnyAsync(e =>
                e.DepartmentId == f.Id &&
                e.EmploymentStatus == "Active"))
        {
            throw new RuleException(
                "Move or deactivate active employees before disabling the department."
            );
        }

        var d = f.Id == 0
            ? new Department()
            : await db.Departments.FindAsync(f.Id)
                ?? throw new AccessException();

        if (f.Id == 0)
        {
            db.Departments.Add(d);
        }

        d.Name = name;
        d.ManagerUserId = f.ManagerUserId;
        d.IsActive = f.IsActive;

        Audit(
            f.Id == 0 ? "Department created" : "Department updated",
            name,
            $"Manager ID: {f.ManagerUserId?.ToString() ?? "Unassigned"}; active: {f.IsActive}."
        );

        await db.SaveChangesAsync();

        return d.DepartmentId;
    });

    public Task<int> DeleteDepartment(int id) => gate.Run(async () =>
    {
        await Admin();

        var d = await db.Departments.FindAsync(id)
            ?? throw new AccessException();

        if (await db.Employees.AnyAsync(e => e.DepartmentId == id))
        {
            throw new RuleException(
                "Department is referenced by employees. Move them before deletion."
            );
        }

        Audit(
            "Department deleted",
            d.Name,
            "Unreferenced department removed."
        );

        db.Departments.Remove(d);

        return id;
    });

    public Task<int> SaveLeaveType(LeaveTypeForm f) => gate.Run(async () =>
    {
        await Admin();

        var name = Rules.Clean(f.Name, 80, "Leave type name");

        if (await db.LeaveTypes.AnyAsync(t =>
                t.Name == name &&
                t.LeaveTypeId != f.Id))
        {
            throw new RuleException(
                "Leave type already exists."
            );
        }

        var t = f.Id == 0
            ? new LeaveType()
            : await db.LeaveTypes.FindAsync(f.Id)
                ?? throw new AccessException();

        if (f.Id != 0 &&
            t.IsBalanceLimited != f.IsBalanceLimited &&
            (await db.LeaveRequests.AnyAsync(l =>
                l.LeaveTypeId == f.Id) ||
             await db.LeaveBalances.AnyAsync(b =>
                b.LeaveTypeId == f.Id)))
        {
            throw new RuleException(
                "Balance policy cannot change after this leave type has referenced records. Create a new type instead."
            );
        }

        if (f.Id == 0)
        {
            db.LeaveTypes.Add(t);
        }

        t.Name = name;
        t.Description = f.Description?.Trim();
        t.IsActive = f.IsActive;
        t.IsBalanceLimited = f.IsBalanceLimited;

        Audit(
            f.Id == 0 ? "Leave type created" : "Leave type updated",
            name,
            $"Balance limited: {f.IsBalanceLimited}; active: {f.IsActive}."
        );

        await db.SaveChangesAsync();

        if (t.IsActive && t.IsBalanceLimited)
        {
            await provisioner.FillMissingAsync(
                Rules.LocalNow.Year,
                leaveTypeId: t.LeaveTypeId
            );
        }

        return t.LeaveTypeId;
    });

    public Task<int> DeleteLeaveType(int id) => gate.Run(async () =>
    {
        await Admin();

        var t = await db.LeaveTypes.FindAsync(id)
            ?? throw new AccessException();

        if (await db.LeaveRequests.AnyAsync(l => l.LeaveTypeId == id) ||
            await db.LeaveBalances.AnyAsync(b => b.LeaveTypeId == id))
        {
            throw new RuleException(
                "Leave type has referenced records. Deactivate instead."
            );
        }

        Audit(
            "Leave type deleted",
            t.Name,
            "Unreferenced type removed."
        );

        db.LeaveTypes.Remove(t);

        return id;
    });

    public Task<int> SaveBalance(BalanceForm f) => gate.Run(async () =>
    {
        await Admin();

        bool create = f.Id == 0;

        if (create)
        {
            if (!await db.Employees.AnyAsync(e =>
                    e.EmployeeId == f.EmployeeId &&
                    e.EmploymentStatus == "Active") ||
                !await db.LeaveTypes.AnyAsync(t =>
                    t.LeaveTypeId == f.LeaveTypeId &&
                    t.IsBalanceLimited &&
                    t.IsActive))
            {
                throw new RuleException(
                    "Choose an active employee and balance-limited leave type."
                );
            }

            if (await db.LeaveBalances.AnyAsync(b =>
                    b.EmployeeId == f.EmployeeId &&
                    b.LeaveTypeId == f.LeaveTypeId &&
                    b.LeaveYear == f.LeaveYear))
            {
                throw new RuleException(
                    "An entitlement already exists for this employee, type and year."
                );
            }

            Rules.Balance(f.EntitlementDays, 0, 0);

            var b = new LeaveBalance
            {
                EmployeeId = f.EmployeeId,
                LeaveTypeId = f.LeaveTypeId,
                LeaveYear = (short)f.LeaveYear,
                EntitlementDays = f.EntitlementDays
            };

            db.LeaveBalances.Add(b);

            await db.SaveChangesAsync();

            Audit(
                "Entitlement created",
                $"BAL-{b.LeaveBalanceId:D3}",
                $"Employee {b.EmployeeId}; type {b.LeaveTypeId}; year {b.LeaveYear}; entitlement {b.EntitlementDays:0.##} days."
            );

            return b.LeaveBalanceId;
        }

        var existing = await db.LeaveBalances
            .Include(b => b.Employee)
            .ThenInclude(e => e.User)
            .Include(b => b.LeaveType)
            .SingleOrDefaultAsync(b => b.LeaveBalanceId == f.Id)
            ?? throw new AccessException();

        if (existing.Version != f.Version)
        {
            throw new RuleException(
                "The balance has changed. Reload before adjusting."
            );
        }

        var reason = Rules.Clean(f.Reason, 500, "Change reason");

        if (f.EntitlementDays == existing.EntitlementDays &&
            f.AdjustmentDays == 0)
        {
            throw new RuleException(
                "Change the entitlement or enter a nonzero adjustment."
            );
        }

        var old = existing.Remaining;
        var oldEntitlement = existing.EntitlementDays;

        Rules.Balance(
            f.EntitlementDays,
            existing.AdjustmentDays + f.AdjustmentDays,
            existing.UsedDays
        );

        existing.EntitlementDays = f.EntitlementDays;
        existing.AdjustmentDays += f.AdjustmentDays;
        existing.Version++;

        Audit(
            "Balance adjusted",
            $"BAL-{existing.LeaveBalanceId:D3} / {existing.Employee.User.PersonnelId} / {existing.LeaveType.Name} / {existing.LeaveYear}",
            $"Previous entitlement: {oldEntitlement:0.##}; " +
            $"new entitlement: {existing.EntitlementDays:0.##}; " +
            $"previous remaining: {old:0.##}; " +
            $"adjustment: {f.AdjustmentDays:+0.##;-0.##;0}; " +
            $"new remaining: {existing.Remaining:0.##}. " +
            $"Reason: {reason}"
        );

        return existing.LeaveBalanceId;
    });

    public Task<int> DeleteBalance(int id, int version) => gate.Run(async () =>
    {
        await Admin();

        var b = await db.LeaveBalances
            .SingleOrDefaultAsync(x => x.LeaveBalanceId == id)
            ?? throw new AccessException();

        if (b.Version != version)
        {
            throw new RuleException(
                "The balance has changed. Reload before deleting."
            );
        }

        // Preserve balances that have been used or are associated
        // with pending/approved leave.
        var yearStart = new DateTime(b.LeaveYear, 1, 1);
        var nextYear = yearStart.AddYears(1);

        if (b.UsedDays != 0 ||
            await db.Requests.AnyAsync(r =>
                r.EmployeeId == b.EmployeeId &&
                (r.Status == States.Pending ||
                 r.Status == States.Approved) &&
                r.Leave != null &&
                r.Leave.LeaveTypeId == b.LeaveTypeId &&
                r.Leave.StartDate >= yearStart &&
                r.Leave.StartDate < nextYear))
        {
            throw new RuleException(
                "This balance has used days or pending/approved leave. Edit it instead to preserve request history."
            );
        }

        // The deletion audit also prevents automatic recreation
        // of this employee/type/year.
        Audit(
            LeaveBalanceProvisioner.DeletionAction,
            LeaveBalanceProvisioner.Key(
                b.EmployeeId,
                b.LeaveTypeId,
                b.LeaveYear
            ),
            $"BAL-{b.LeaveBalanceId:D3} deleted; " +
            $"employee {b.EmployeeId}; " +
            $"type {b.LeaveTypeId}; " +
            $"year {b.LeaveYear}; " +
            $"entitlement {b.EntitlementDays:0.##}; " +
            $"adjustment {b.AdjustmentDays:0.##}. " +
            "Manual re-addition remains allowed."
        );

        db.LeaveBalances.Remove(b);

        return id;
    });
}
