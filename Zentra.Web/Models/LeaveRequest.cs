using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public class LeaveRequest
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int RequestId { get; set; }

    public WorkforceRequest Request { get; set; } = null!;

    public int LeaveTypeId { get; set; }

    public LeaveType LeaveType { get; set; } = null!;

    [Column(TypeName = "date")]
    public DateTime StartDate { get; set; }

    [Column(TypeName = "date")]
    public DateTime EndDate { get; set; }

    [Column(TypeName = "decimal(6,2)")]
    public decimal ChargeableDays { get; set; }
}
