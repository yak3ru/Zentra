
using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;
using Zentra.Web.ViewModels;

namespace Zentra.Web.Services;

public class RequestService(
    ApplicationDbContext db,
    WriteGate gate,
    PortalAccess access)
{
    public async Task<WorkforceRequest> Find(int id, bool history = false)
    {
        var q = access.WithDetails(access.Requests());

        if (history)
        {
            q = q.Include(r => r.History)
                .ThenInclude(h => h.Actor);
        }

        return await q.SingleOrDefaultAsync(r => r.RequestId == id)
            ?? throw new AccessException();
    }

    // Shared by the review screen and the transactional authorization check.
    public static bool CanReview(
        string role,
        int actorId,
        WorkforceRequest request) =>
        request.Status == States.Pending &&
        request.Employee.UserId != actorId &&
        (role == Roles.Admin ||
         (role == Roles.Manager &&
          request.Employee.Department.IsActive &&
          request.Employee.Department.ManagerUserId == actorId));

    public static RequestForm Form(WorkforceRequest r) => new()
    {
        Id = r.RequestId,
        Version = r.Version,
        Kind = r.RequestType,
        Reason = r.Reason,
        LeaveTypeId = r.Leave?.LeaveTypeId,
        StartDate = r.Leave?.StartDate.ToString("yyyy-MM-dd"),
        EndDate = r.Leave?.EndDate.ToString("yyyy-MM-dd"),
        WorkDate = (r.Overtime?.WorkDate ??
                    r.Undertime?.WorkDate)?.ToString("yyyy-MM-dd"),
        StartTime = (r.Overtime?.StartTime ??
                     r.Undertime?.RequestedDeparture)?.ToString(@"hh\:mm"),
        EndTime = (r.Overtime?.EndTime ??
                   r.Undertime?.ScheduledEnd)?.ToString(@"hh\:mm")
    };

    public Task<int> Save(RequestForm form) => gate.Run(async () =>
    {
        await gate.Actor(access.Id, access.Stamp, Roles.Employee);

        var employee = await access.OwnEmployee();

        bool create = form.Id == 0;

        if (!RequestKinds.All.Contains(form.Kind))
        {
            throw new RuleException("Choose a request type.");
        }

        var r = create
            ? new WorkforceRequest
            {
                EmployeeId = employee.EmployeeId,
                RequestType = form.Kind
            }
            : await Find(form.Id);

        if (r.EmployeeId != employee.EmployeeId)
        {
            throw new AccessException();
        }

        if (!create)
        {
            Rules.Pending(r, form.Version);

            if (r.RequestType != form.Kind)
            {
                throw new RuleException(
                    "Request type cannot be changed."
                );
            }
        }

        var reason = Rules.Clean(form.Reason, 500, "Reason");

        var proposed = await Validate(
            form,
            employee.EmployeeId,
            r.RequestId,
            false
        );

        r.Reason = reason;
        r.UpdatedAtUtc = DateTime.UtcNow;

        if (create)
        {
            db.Requests.Add(r);
        }
        else
        {
            r.Version++;
        }

        if (form.Kind == RequestKinds.Leave)
        {
            if (r.Leave == null)
            {
                r.Leave = new LeaveRequest();
            }

            r.Leave.LeaveTypeId = proposed.Leave!.LeaveTypeId;
            r.Leave.StartDate = proposed.Leave.StartDate;
            r.Leave.EndDate = proposed.Leave.EndDate;
            r.Leave.ChargeableDays = proposed.Leave.ChargeableDays;
        }

        if (form.Kind == RequestKinds.Overtime)
        {
            if (r.Overtime == null)
            {
                r.Overtime = new OvertimeRequest();
            }

            r.Overtime.WorkDate = proposed.Overtime!.WorkDate;
            r.Overtime.StartTime = proposed.Overtime.StartTime;
            r.Overtime.EndTime = proposed.Overtime.EndTime;
            r.Overtime.DurationMinutes = proposed.Overtime.DurationMinutes;
        }

        if (form.Kind == RequestKinds.Undertime)
        {
            if (r.Undertime == null)
            {
                r.Undertime = new UndertimeRequest();
            }

            r.Undertime.WorkDate = proposed.Undertime!.WorkDate;
            r.Undertime.RequestedDeparture = proposed.Undertime.RequestedDeparture;
            r.Undertime.ScheduledEnd = proposed.Undertime.ScheduledEnd;
            r.Undertime.DurationMinutes = proposed.Undertime.DurationMinutes;
        }

        Log(
            r,
            create ? "Submitted" : "Edited",
            create ? null : States.Pending,
            States.Pending,
            create ? "Request submitted." : "Pending request updated."
        );

        // Save here so the generated parent ID is available to the caller.
        // Gate commits all rows atomically.
        await db.SaveChangesAsync();

        return r.RequestId;
    });

    public Task<int> Cancel(int id, int version) => gate.Run(async () =>
    {
        await gate.Actor(access.Id, access.Stamp, Roles.Employee);

        var r = await Find(id);

        Rules.Pending(r, version);

        r.Status = States.Cancelled;
        r.UpdatedAtUtc = DateTime.UtcNow;
        r.Version++;

        Log(
            r,
            "Cancelled",
            States.Pending,
            States.Cancelled,
            "Cancelled by employee."
        );

        return id;
    });

    public Task<int> Decide(DecisionForm form) => gate.Run(async () =>
    {
        if (access.Role is not (Roles.Admin or Roles.Manager))
        {
            throw new AccessException();
        }

        var actor = await gate.Actor(
            access.Id,
            access.Stamp,
            access.Role
        );

        var r = await Find(form.Id);

        Rules.Pending(r, form.Version);

        if (!CanReview(actor.Role, actor.UserId, r))
        {
            throw new AccessException();
        }

        if (form.Decision is not (States.Approved or States.Rejected))
        {
            throw new RuleException("Choose approve or reject.");
        }

        var comment = form.Comment?.Trim();

        if (form.Decision == States.Rejected)
        {
            comment = Rules.Clean(comment, 500, "Rejection reason");
        }

        if (comment?.Length > 500)
        {
            throw new RuleException(
                "Comment must be at most 500 characters."
            );
        }

        if (form.Decision == States.Approved)
        {
            if (r.Employee.EmploymentStatus != "Active" ||
                !r.Employee.User.IsActive)
            {
                throw new RuleException(
                    "The employee is inactive. The request cannot be approved."
                );
            }

            var proposed = await Validate(
                Form(r),
                r.EmployeeId,
                r.RequestId,
                true
            );

            if (r.Leave != null)
            {
                if (proposed.Leave!.ChargeableDays != r.Leave.ChargeableDays)
                {
                    throw new RuleException(
                        "Calculated leave days have changed. Ask the employee to edit the request."
                    );
                }

                var type = await db.LeaveTypes
                    .SingleAsync(x => x.LeaveTypeId == r.Leave.LeaveTypeId);

                if (type.IsBalanceLimited)
                {
                    var balance = await db.LeaveBalances
                        .SingleOrDefaultAsync(b =>
                            b.EmployeeId == r.EmployeeId &&
                            b.LeaveTypeId == type.LeaveTypeId &&
                            b.LeaveYear == r.Leave.StartDate.Year)
                        ?? throw new RuleException(
                            "No annual leave entitlement exists."
                        );

                    Rules.Balance(
                        balance.EntitlementDays,
                        balance.AdjustmentDays,
                        balance.UsedDays + r.Leave.ChargeableDays
                    );

                    balance.UsedDays += r.Leave.ChargeableDays;
                    balance.Version++;
                }
            }
        }

        r.Status = form.Decision;
        r.ReviewerUserId = actor.UserId;
        r.DecidedAtUtc = DateTime.UtcNow;
        r.UpdatedAtUtc = DateTime.UtcNow;
        r.DecisionReason = string.IsNullOrEmpty(comment)
            ? null
            : comment;
        r.Version++;

        Log(
            r,
            form.Decision,
            States.Pending,
            form.Decision,
            r.DecisionReason
        );

        return r.RequestId;
    });

    private void Log(
        WorkforceRequest r,
        string action,
        string? from,
        string to,
        string? comment) =>
        r.History.Add(new RequestHistory
        {
            ActorUserId = access.Id,
            Action = action,
            FromStatus = from,
            ToStatus = to,
            Comment = comment
        });

    private async Task<WorkforceRequest> Validate(
        RequestForm f,
        int employeeId,
        int exclude,
        bool approval)
    {
        var others = await db.Requests
            .Where(r =>
                r.EmployeeId == employeeId &&
                r.RequestId != exclude &&
                (r.Status == States.Pending ||
                 r.Status == States.Approved))
            .Include(r => r.Leave)
            .Include(r => r.Overtime)
            .Include(r => r.Undertime)
            .ToListAsync();

        var r = new WorkforceRequest
        {
            RequestType = f.Kind
        };

        if (f.Kind == RequestKinds.Leave)
        {
            var type = await db.LeaveTypes
                .SingleOrDefaultAsync(t =>
                    t.LeaveTypeId == f.LeaveTypeId &&
                    (t.IsActive || approval))
                ?? throw new RuleException(
                    "Select an available leave type."
                );

            var start = Rules.ParseDate(f.StartDate);
            var end = Rules.ParseDate(f.EndDate);
            var days = Rules.Workdays(start, end);

            if (others.Any(x =>
                    x.Leave != null &&
                    Rules.Overlap(
                        start,
                        end,
                        x.Leave.StartDate,
                        x.Leave.EndDate)))
            {
                throw new RuleException(
                    "Leave overlaps another pending or approved leave request."
                );
            }

            if (others.Any(x =>
                    x.Status == States.Approved &&
                    (x.Overtime != null || x.Undertime != null) &&
                    x.WorkDate >= start &&
                    x.WorkDate <= end))
            {
                throw new RuleException(
                    "Leave conflicts with approved overtime or undertime."
                );
            }

            if (type.IsBalanceLimited)
            {
                var b = await db.LeaveBalances
                    .SingleOrDefaultAsync(b =>
                        b.EmployeeId == employeeId &&
                        b.LeaveTypeId == type.LeaveTypeId &&
                        b.LeaveYear == start.Year);

                if (b == null || b.Remaining < days)
                {
                    throw new RuleException(
                        "Insufficient leave balance for the selected type and year."
                    );
                }
            }

            r.Leave = new()
            {
                LeaveTypeId = type.LeaveTypeId,
                StartDate = start,
                EndDate = end,
                ChargeableDays = days
            };
        }
        else if (f.Kind is RequestKinds.Overtime or RequestKinds.Undertime)
        {
            var date = Rules.ParseDate(f.WorkDate);
            var start = Rules.ParseTime(f.StartTime);
            var end = Rules.ParseTime(f.EndTime);
            var mins = Rules.Minutes(start, end);

            if (others.Any(x =>
                    x.Status == States.Approved &&
                    x.Leave != null &&
                    date >= x.Leave.StartDate &&
                    date <= x.Leave.EndDate))
            {
                throw new RuleException(
                    "Time request conflicts with approved leave."
                );
            }

            foreach (var other in others.Where(x => x.WorkDate == date))
            {
                if (other.Overtime is { } o &&
                    Rules.Overlap(
                        start,
                        end,
                        o.StartTime,
                        o.EndTime) ||
                    other.Undertime is { } u &&
                    Rules.Overlap(
                        start,
                        end,
                        u.RequestedDeparture,
                        u.ScheduledEnd))
                {
                    throw new RuleException(
                        "The time interval overlaps another pending or approved request."
                    );
                }
            }

            if (f.Kind == RequestKinds.Overtime)
            {
                r.Overtime = new()
                {
                    WorkDate = date,
                    StartTime = start,
                    EndTime = end,
                    DurationMinutes = mins
                };
            }
            else
            {
                r.Undertime = new()
                {
                    WorkDate = date,
                    RequestedDeparture = start,
                    ScheduledEnd = end,
                    DurationMinutes = mins
                };
            }
        }
        else
        {
            throw new RuleException("Unsupported request type.");
        }

        return r;
    }
}
