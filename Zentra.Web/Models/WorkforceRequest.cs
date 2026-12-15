using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public class WorkforceRequest
{
    [Key]
    public int RequestId { get; set; }

    public int EmployeeId { get; set; }

    public Employee Employee { get; set; } = null!;

    [Required, MaxLength(20)]
    public string RequestType { get; set; } = "";

    [Required, MaxLength(500)]
    public string Reason { get; set; } = "";

    [Required, MaxLength(20)]
    public string Status { get; set; } = States.Pending;

    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public int? ReviewerUserId { get; set; }

    public User? Reviewer { get; set; }

    public DateTime? DecidedAtUtc { get; set; }

    [MaxLength(500)]
    public string? DecisionReason { get; set; }

    [ConcurrencyCheck]
    public int Version { get; set; } = 1;

    public LeaveRequest? Leave { get; set; }

    public OvertimeRequest? Overtime { get; set; }

    public UndertimeRequest? Undertime { get; set; }

    public List<RequestHistory> History { get; set; } = [];

    [NotMapped]
    public string Code => $"REQ-{RequestId:D4}";

    [NotMapped]
    public DateTime WorkDate =>
        Leave?.StartDate ?? Overtime?.WorkDate ?? Undertime?.WorkDate ?? default;

    [NotMapped]
    public string DateLabel =>
        Leave is { } l && l.StartDate != l.EndDate
            ? $"{l.StartDate:dd MMM} – {l.EndDate:dd MMM yyyy}"
            : $"{WorkDate:dd MMM yyyy}";

    [NotMapped]
    public string DurationLabel =>
        Leave is { } a
            ? $"{a.ChargeableDays:0.##} day(s)"
            : $"{(Overtime?.DurationMinutes ?? Undertime?.DurationMinutes ?? 0)/60m:0.##} hrs";
}
