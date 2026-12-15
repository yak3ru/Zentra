using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public class LeaveBalance
{
    public int LeaveBalanceId { get; set; }

    public int EmployeeId { get; set; }

    public Employee Employee { get; set; } = null!;

    public int LeaveTypeId { get; set; }

    public LeaveType LeaveType { get; set; } = null!;

    public short LeaveYear { get; set; }

    [Column(TypeName = "decimal(6,2)")]
    public decimal EntitlementDays { get; set; }

    [Column(TypeName = "decimal(6,2)")]
    public decimal AdjustmentDays { get; set; }

    [Column(TypeName = "decimal(6,2)")]
    public decimal UsedDays { get; set; }

    [ConcurrencyCheck]
    public int Version { get; set; } = 1;

    [NotMapped]
    public decimal Remaining => EntitlementDays + AdjustmentDays - UsedDays;
}
