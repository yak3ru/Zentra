using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;

namespace Zentra.Web.Services;

// Called inside WriteGate so automatic allocations and administrative edits
// cannot race each other. Existing entitlements are never overwritten.
public class LeaveBalanceProvisioner(ApplicationDbContext db)
{
    public const string DeletionAction = "Leave balance deleted";

    public static string Key(int employeeId, int leaveTypeId, int year)
        => $"AUTO-BAL:{employeeId}:{leaveTypeId}:{year}";

    // Illustrative company policy for the academic prototype, not legal entitlements.
    public static decimal DefaultDays(string name) => name.Trim().ToUpperInvariant() switch
    {
        "VACATION LEAVE" => 15m,
        "SICK LEAVE" => 10m,
        "EMERGENCY LEAVE" => 3m,
        "BEREAVEMENT LEAVE" => 3m,
        _ => 10m
    };

    public async Task FillMissingAsync(int year, int? employeeId = null, int? leaveTypeId = null)
    {
        if (year is < 1900 or > 2100)
            return;

        var employees = await db.Employees.AsNoTracking()
            .Where(e => e.EmploymentStatus == "Active" && e.User.IsActive &&
                e.User.Role == Roles.Employee && e.Department.IsActive &&
                (!employeeId.HasValue || e.EmployeeId == employeeId.Value))
            .Select(e => e.EmployeeId)
            .ToListAsync();

        var types = await db.LeaveTypes.AsNoTracking()
            .Where(t => t.IsActive && t.IsBalanceLimited &&
                (!leaveTypeId.HasValue || t.LeaveTypeId == leaveTypeId.Value))
            .Select(t => new { t.LeaveTypeId, t.Name })
            .ToListAsync();

        if (employees.Count == 0 || types.Count == 0)
            return;

        var existing = await db.LeaveBalances.AsNoTracking()
            .Where(b => b.LeaveYear == year)
            .Select(b => new { b.EmployeeId, b.LeaveTypeId })
            .ToListAsync();
        var present = existing.Select(b => (b.EmployeeId, b.LeaveTypeId)).ToHashSet();

        // Deleting a balance is an explicit admin decision. Preserve it through restarts,
        // without adding another table or changing the existing database schema.
        var deleted = (await db.AuditRecords.AsNoTracking()
            .Where(a => a.Action == DeletionAction)
            .Select(a => a.Target)
            .ToListAsync()).ToHashSet(StringComparer.Ordinal);

        var missing = (from employee in employees
                       from type in types
                       where !present.Contains((employee, type.LeaveTypeId)) &&
                             !deleted.Contains(Key(employee, type.LeaveTypeId, year))
                       select (EmployeeId: employee, Type: type)).ToList();
        if (missing.Count == 0)
            return;

        // Recover already-approved days if importing older data with missing balances.
        // Never reset consumption from an existing approval to zero.
        var start = new DateTime(year, 1, 1);
        var end = start.AddYears(1);
        var approvals = await db.Requests.AsNoTracking()
            .Where(r => r.Status == States.Approved && r.Leave != null &&
                r.Leave.StartDate >= start && r.Leave.StartDate < end)
            .Select(r => new { r.EmployeeId, r.Leave!.LeaveTypeId, r.Leave.ChargeableDays })
            .ToListAsync();
        var used = approvals.GroupBy(r => (r.EmployeeId, r.LeaveTypeId))
            .ToDictionary(g => g.Key, g => g.Sum(r => r.ChargeableDays));

        foreach (var entry in missing)
        {
            decimal consumed = used.GetValueOrDefault((entry.EmployeeId, entry.Type.LeaveTypeId));
            decimal entitlement = Math.Max(DefaultDays(entry.Type.Name), consumed);
            Rules.Balance(entitlement, 0m, consumed);
            db.LeaveBalances.Add(new LeaveBalance
            {
                EmployeeId = entry.EmployeeId,
                LeaveTypeId = entry.Type.LeaveTypeId,
                LeaveYear = (short)year,
                EntitlementDays = entitlement,
                AdjustmentDays = 0m,
                UsedDays = consumed,
                Version = 1
            });
        }
        // WriteGate saves and commits these changes with the caller's transaction.
    }
}

// Reconcile existing employees on the first authenticated request after startup
// and again when the Manila calendar year changes. Each app instance checks once
// per year; WriteGate and the unique database key protect multi-instance setups.
public class AnnualLeaveInitializer(IServiceScopeFactory scopes)
{
    private readonly SemaphoreSlim mutex = new(1, 1);
    private int initializedYear;

    public async Task EnsureCurrentYearAsync(CancellationToken cancellationToken)
    {
        int year = Rules.ManilaNow.Year;
        if (Volatile.Read(ref initializedYear) == year)
            return;

        await mutex.WaitAsync(cancellationToken);
        try
        {
            year = Rules.ManilaNow.Year;
            if (initializedYear == year)
                return;

            await using var scope = scopes.CreateAsyncScope();
            var gate = scope.ServiceProvider.GetRequiredService<WriteGate>();
            var provisioner = scope.ServiceProvider.GetRequiredService<LeaveBalanceProvisioner>();
            await gate.Run(async () =>
            {
                await provisioner.FillMissingAsync(year);
                return true;
            });
            Volatile.Write(ref initializedYear, year);
        }
        finally
        {
            mutex.Release();
        }
    }
}
