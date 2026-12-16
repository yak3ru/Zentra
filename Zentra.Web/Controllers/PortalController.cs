using Microsoft.AspNetCore.Mvc;
using Zentra.Web.Models;
using Zentra.Web.Services;
using Zentra.Web.ViewModels;

namespace Zentra.Web.Controllers;

public abstract class PortalController : Controller
{
    // Error Handling
    protected IActionResult ProblemResult(Exception ex, string back)
    {
        if (ex is AccessException)
        {
            return Forbid();
        }

        LogUnexpectedFailure(ex);

        TempData["Error"] = ex is RuleException
            ? ex.Message
            : "The change could not be confirmed. Reload and check the record before trying again.";

        return Redirect(back);
    }

    protected bool AddFailure(Exception ex)
    {
        if (ex is AccessException)
        {
            return false;
        }

        LogUnexpectedFailure(ex);

        ModelState.AddModelError(
            "",
            ex is RuleException
                ? ex.Message
                : "The change could not be confirmed. Reload and check the record before trying again."
        );

        return true;
    }

    private void LogUnexpectedFailure(Exception ex)
    {
        if (ex is not RuleException and not AccessException)
        {
            HttpContext.RequestServices.GetRequiredService<ILogger<PortalController>>()
                .LogError(ex, "A portal operation failed.");
        }
    }

    // Account Status
    protected static string Active(bool value)
    {
        return value ? "Active" : "Inactive";
    }

    // Table Cell Helpers
    protected static Cell Text(string? text)
    {
        return new Cell(text ?? "—");
    }

    protected static Cell Link(string text, string url)
    {
        return new Cell(text, url);
    }

    protected static Cell Status(string status)
    {
        return new Cell(status, null, status);
    }

    // Dropdown Options
    protected static List<SelectOption> Options(
        IEnumerable<string> values,
        string all)
    {
        return new[]
        {
            new SelectOption("", all)
        }
        .Concat(values.Select(value =>
            new SelectOption(value, value)))
        .ToList();
    }

    // Search Query
    protected static string Query(string? value)
    {
        return value?.Trim() ?? "";
    }

    // Pagination
    protected static int PageNumber(
        int page,
        int count,
        int size = 8)
    {
        int totalPages = Math.Max(
            1,
            (int)Math.Ceiling(count / (double)size)
        );

        return Math.Clamp(page, 1, totalPages);
    }

    // Request Table Rows
    protected static Cell[] RequestRow(
        WorkforceRequest request,
        string role)
    {
        var cells = new List<Cell>
        {
            Link(
                request.Code,
                $"/Requests/Details/{request.RequestId}"
            )
        };

        // Managers and administrators can see employee names.
        if (role != Roles.Employee)
        {
            cells.Add(Text(request.Employee.FullName));
        }

        // Only administrators see the department column.
        if (role == Roles.Admin)
        {
            cells.Add(Text(request.Employee.Department.Name));
        }

        var actionLabel =
            (role == Roles.Manager || role == Roles.Admin) &&
            request.Status == States.Pending
                ? "Review"
                : "View";

        cells.AddRange(
        [
            Text(request.RequestType),
            Text(request.DateLabel),
            Text(request.DurationLabel),
            Text(Rules.Local(request.SubmittedAtUtc).Split(',')[0]),
            Status(request.Status) with { IsOverdue = request.IsOverdue(Rules.LocalNow) },

            Link(
                actionLabel,
                $"/Requests/Details/{request.RequestId}"
            )
        ]);

        return cells.ToArray();
    }

    // Role-Specific Request Table Headers
    protected static string[] RequestHeaders(string role)
    {
        if (role == Roles.Employee)
        {
            return
            [
                "Request ID",
                "Type",
                "Work / leave date",
                "Duration",
                "Submitted",
                "Status",
                "Action"
            ];
        }

        if (role == Roles.Manager)
        {
            return
            [
                "Request ID",
                "Employee",
                "Type",
                "Work / leave date",
                "Duration",
                "Submitted",
                "Status",
                "Action"
            ];
        }

        return
        [
            "Request ID",
            "Employee",
            "Department",
            "Type",
            "Work / leave date",
            "Duration",
            "Submitted",
            "Status",
            "Action"
        ];
    }
}