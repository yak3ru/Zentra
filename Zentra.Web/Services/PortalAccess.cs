
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;

namespace Zentra.Web.Services;

public class PortalAccess(
    IHttpContextAccessor accessor,
    ApplicationDbContext db)
{
    public ClaimsPrincipal Principal => accessor.HttpContext!.User;

    public int Id =>
        int.TryParse(
            Principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out int id
        ) ? id : 0;

    public string Stamp =>
        Principal.FindFirstValue("stamp") ?? "";

    public string Role =>
        Principal.FindFirstValue(ClaimTypes.Role) ?? "";

    public string PersonnelId =>
        Principal.FindFirstValue("personnel") ?? "";

    public IQueryable<Employee> Employees() => Role switch
    {
        Roles.Admin => db.Employees,

        Roles.Manager => db.Employees.Where(e =>
            e.Department.IsActive &&
            e.Department.ManagerUserId == Id),

        Roles.Employee => db.Employees.Where(e =>
            e.UserId == Id),

        _ => db.Employees.Where(e => false)
    };

    public IQueryable<WorkforceRequest> Requests()
    {
        var employees = Employees();

        return db.Requests.Where(r =>
            employees.Any(e => e.EmployeeId == r.EmployeeId));
    }

    public IQueryable<WorkforceRequest> WithDetails(
        IQueryable<WorkforceRequest> query) =>
        query
            .Include(r => r.Employee)
                .ThenInclude(e => e.User)
            .Include(r => r.Employee)
                .ThenInclude(e => e.Department)
            .Include(r => r.Leave)
                .ThenInclude(l => l!.LeaveType)
            .Include(r => r.Overtime)
            .Include(r => r.Undertime)
            .Include(r => r.Reviewer);

    public IQueryable<LeaveBalance> Balances()
    {
        var employees = Employees();

        return db.LeaveBalances.Where(b =>
            employees.Any(e => e.EmployeeId == b.EmployeeId));
    }

    public async Task<Employee> OwnEmployee() =>
        await db.Employees
            .Include(e => e.Department)
            .Include(e => e.User)
            .SingleOrDefaultAsync(e =>
                e.UserId == Id &&
                e.EmploymentStatus == "Active" &&
                e.Department.IsActive)
        ?? throw new AccessException();
}
