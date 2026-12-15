using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;
using Zentra.Web.Services;
using Zentra.Web.ViewModels;

namespace Zentra.Web.Controllers;

public class RequestsController(
    ApplicationDbContext db,
    PortalAccess access,
    RequestService service
) : PortalController
{
    // Request Listing and Filtering
    [HttpGet]
    public async Task<IActionResult> Index(
        string? kind,
        string? status,
        string? search,
        string? date,
        int? department,
        int? employee,
        bool history = false,
        int page = 1,
        bool partial = false)
    {
        var query = access.Requests();

        kind = RequestKinds.All.Contains(kind) ? kind : "";
        status = States.All.Contains(status) ? status : "";

        search = Query(search);
        date = Query(date);

        // Manager request history excludes pending requests.
        if (access.Role == Roles.Manager && history)
        {
            query = query.Where(r => r.Status != States.Pending);
        }

        // Filter by request type.
        if (kind != "")
        {
            query = query.Where(r => r.RequestType == kind);
        }

        // Filter by request status.
        if (status != "")
        {
            query = query.Where(r => r.Status == status);
        }

        // Search by request ID, personnel ID, or employee name.
        if (search != "")
        {
            var idText = search.StartsWith(
                "REQ-",
                StringComparison.OrdinalIgnoreCase
            )
                ? search[4..]
                : search;

            int.TryParse(idText, out var id);

            if (access.Role == Roles.Employee)
            {
                query = query.Where(r => r.RequestId == id);
            }
            else
            {
                query = query.Where(r =>
                    r.RequestId == id ||
                    r.Employee.User.PersonnelId.Contains(search) ||
                    (r.Employee.FirstName + " " +
                     r.Employee.LastName).Contains(search));
            }
        }

        // Filter by submission date using the system's local time zone.
        if (DateTime.TryParseExact(
                date,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var submitted
            ) &&
            submitted.Year is >= 1900 and <= 2100)
        {
            var localStart = DateTime.SpecifyKind(submitted.Date, DateTimeKind.Unspecified);
            var localEnd = localStart.AddDays(1);
            var from = TimeZoneInfo.ConvertTimeToUtc(localStart, Rules.ManilaZone);
            var to = TimeZoneInfo.ConvertTimeToUtc(localEnd, Rules.ManilaZone);

            query = query.Where(r =>
                r.SubmittedAtUtc >= from &&
                r.SubmittedAtUtc < to);
        }

        // Administrators can filter by department.
        if (access.Role == Roles.Admin &&
            department.HasValue &&
            department > 0)
        {
            query = query.Where(r =>
                r.Employee.DepartmentId == department);
        }

        // Managers and administrators can filter by employee.
        if (access.Role != Roles.Employee &&
            employee.HasValue &&
            employee > 0)
        {
            query = query.Where(r =>
                r.EmployeeId == employee);
        }

        // Retrieve paginated request records.
        int total = await query.CountAsync();

        page = PageNumber(page, total);

        var rows = await access.WithDetails(query)
            .AsNoTracking()
            .OrderByDescending(r => r.SubmittedAtUtc)
            .ThenByDescending(r => r.RequestId)
            .Skip((page - 1) * 8)
            .Take(8)
            .ToListAsync();

        // Determine the appropriate page title.
        var title = kind != ""
            ? kind
            : access.Role == Roles.Employee
                ? "My requests"
                : history
                    ? "Request history"
                    : "Request queue";

        var model = new TablePage
        {
            Title = title!,

            Subtitle = access.Role == Roles.Employee
                ? "View and track your workforce requests."
                : access.Role == Roles.Manager
                    ? "Review requests within your assigned departments."
                    : "Review and track requests across all departments.",

            FormUrl = "/Requests/Index",

            Ajax = access.Role == Roles.Manager,

            AddLabel = access.Role == Roles.Employee
                ? "New request"
                : null,

            AddUrl = access.Role == Roles.Employee
                ? kind == ""
                    ? "/Requests/Choose"
                    : $"/Requests/Create?kind={kind}"
                : null,

            Headers = RequestHeaders(access.Role),

            Rows = rows
                .Select(r => RequestRow(r, access.Role))
                .ToList(),

            Page = page,
            Total = total
        };

        // Configure request filters.
        model.Filters.Add(new(
            "search",
            "Search requests",
            search
        ));

        model.Filters.Add(new(
            "kind",
            "Type",
            kind!,
            Options(RequestKinds.All, "All types")
        ));

        var availableStatuses =
            history && access.Role == Roles.Manager
                ? States.All.Where(s => s != States.Pending)
                : States.All;

        model.Filters.Add(new(
            "status",
            "Status",
            status!,
            Options(availableStatuses, "All statuses")
        ));

        model.Filters.Add(new(
            "date",
            "Submitted date",
            date,
            null,
            "date"
        ));

        if (history)
        {
            model.Filters.Add(new(
                "history",
                "",
                "true",
                null,
                "hidden"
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

        // Department filter for administrators.
        if (access.Role == Roles.Admin)
        {
            var departments = await db.Departments
                .OrderBy(d => d.Name)
                .ToListAsync();

            var departmentOptions = new[]
            {
                new SelectOption("", "All departments")
            }
            .Concat(departments.Select(d =>
                new SelectOption(
                    d.DepartmentId.ToString(),
                    d.Name
                )))
            .ToList();

            model.Filters.Add(new(
                "department",
                "Department",
                department?.ToString() ?? "",
                departmentOptions
            ));
        }

        ViewData["Title"] = title;

        // Return only the table for AJAX requests.
        if (partial)
        {
            return PartialView("_Table", model);
        }

        return View("~/Views/Shared/TablePage.cshtml", model);
    }

    // Request Type Selection
    [Authorize(Roles = Roles.Employee)]
    public IActionResult Choose()
    {
        return View();
    }

    // Create Request
    [Authorize(Roles = Roles.Employee)]
    [HttpGet]
    public async Task<IActionResult> Create(
        string kind = RequestKinds.Leave)
    {
        if (!RequestKinds.All.Contains(kind))
        {
            return BadRequest();
        }

        return await Editor(new RequestForm
        {
            Kind = kind,
            StartDate = Rules.LocalNow.ToString("yyyy-MM-dd"),
            EndDate = Rules.LocalNow.ToString("yyyy-MM-dd"),
            WorkDate = Rules.LocalNow.ToString("yyyy-MM-dd")
        });
    }

    // Edit Pending Request
    [Authorize(Roles = Roles.Employee)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        try
        {
            var request = await service.Find(id);

            if (request.Status != States.Pending)
            {
                return ProblemResult(
                    new RuleException(
                        "Processed requests are read-only."
                    ),
                    $"/Requests/Details/{id}"
                );
            }

            return await Editor(RequestService.Form(request));
        }
        catch (AccessException)
        {
            return Forbid();
        }
    }

    // Save New or Updated Request
    [Authorize(Roles = Roles.Employee)]
    [HttpPost]
    public async Task<IActionResult> Save(RequestForm form)
    {
        if (!RequestKinds.All.Contains(form.Kind))
        {
            TempData["Error"] = "Choose a valid request type before submitting.";
            return RedirectToAction(nameof(Choose));
        }

        if (ModelState.IsValid)
        {
            try
            {
                var id = await service.Save(form);

                TempData["Success"] = form.Id == 0
                    ? "Request submitted successfully."
                    : "Request updated successfully.";

                return RedirectToAction(
                    nameof(Details),
                    new { id }
                );
            }
            catch (Exception ex) when (
                ex is RuleException or
                AccessException or
                DbUpdateException or
                System.Data.Common.DbException)
            {
                if (!AddFailure(ex))
                {
                    return Forbid();
                }
            }
        }

        return await Editor(form);
    }

    // Prepare Request Editor
    private async Task<IActionResult> Editor(RequestForm form)
    {
        try
        {
            var employee = await access.OwnEmployee();

            var types = await db.LeaveTypes
                .Where(t => t.IsActive)
                .OrderBy(t => t.Name)
                .ToListAsync();

            var balances = await access.Balances()
                .Include(b => b.LeaveType)
                .ToListAsync();

            var model = new RequestEditor
            {
                Form = form,
                Employee = employee,
                Types = types,
                Balances = balances
            };

            return View("Editor", model);
        }
        catch (AccessException)
        {
            return Forbid();
        }
    }

    // Request Details
    [HttpGet]
    public Task<IActionResult> Details(int id)
    {
        return RenderDetails(id);
    }

    private async Task<IActionResult> RenderDetails(
        int id,
        DecisionForm? attempt = null)
    {
        try
        {
            var request = await service.Find(id, true);

            LeaveBalance? balance = null;

            // Retrieve the corresponding annual leave balance.
            if (request.Leave != null)
            {
                balance = await access.Balances()
                    .SingleOrDefaultAsync(b =>
                        b.EmployeeId == request.EmployeeId &&
                        b.LeaveTypeId == request.Leave.LeaveTypeId &&
                        b.LeaveYear == request.Leave.StartDate.Year);
            }

            // Preserve decision input when validation fails.
            if (attempt != null)
            {
                ViewData["DecisionKind"] = attempt.Decision;
                ViewData["DecisionComment"] = attempt.Comment;
            }

            // Employees can edit only their own pending requests.
            bool canEdit =
                access.Role == Roles.Employee &&
                request.Status == States.Pending;

            // Administrators can review all requests; managers are limited to their assigned departments.
            bool canReview =
                RequestService.CanReview(access.Role, access.Id, request);

            var model = new RequestDetails(
                request,
                balance,
                canEdit,
                canReview
            );

            return View("Details", model);
        }
        catch (AccessException)
        {
            return Forbid();
        }
    }

    // Cancel Pending Request
    [Authorize(Roles = Roles.Employee)]
    [HttpPost]
    public async Task<IActionResult> Cancel(
        int id,
        int version)
    {
        if (!ModelState.IsValid || id <= 0 || version <= 0)
        {
            TempData["Error"] = "Invalid cancellation details. Reload the request and try again.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await service.Cancel(id, version);

            TempData["Success"] = "Request cancelled.";

            return RedirectToAction(
                nameof(Details),
                new { id }
            );
        }
        catch (Exception ex) when (
            ex is RuleException or
            AccessException or
            DbUpdateException or
                System.Data.Common.DbException)
        {
            return ProblemResult(
                ex,
                $"/Requests/Details/{id}"
            );
        }
    }

    // Approve or Reject Request
    [Authorize(Roles = Roles.Manager + "," + Roles.Admin)]
    [HttpPost]
    public async Task<IActionResult> Decide(DecisionForm form)
    {
        if (form.Id <= 0 || form.Version <= 0)
        {
            TempData["Error"] = "Invalid review details. Reload the request and try again.";
            return RedirectToAction(nameof(Index));
        }

        if (ModelState.IsValid)
        {
            try
            {
                await service.Decide(form);

                TempData["Success"] =
                    $"Request {form.Decision.ToLowerInvariant()} successfully.";

                return RedirectToAction(
                    nameof(Details),
                    new { id = form.Id }
                );
            }
            catch (Exception ex) when (
                ex is RuleException or
                AccessException or
                DbUpdateException or
                System.Data.Common.DbException)
            {
                if (!AddFailure(ex))
                {
                    return Forbid();
                }
            }
        }

        return await RenderDetails(form.Id, form);
    }
}