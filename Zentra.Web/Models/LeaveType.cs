using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public class LeaveType
{
    public int LeaveTypeId { get; set; }

    [Required, MaxLength(80)]
    public string Name { get; set; } = "";

    [MaxLength(255)]
    public string? Description { get; set; }

    public bool IsBalanceLimited { get; set; } = true;

    public bool IsActive { get; set; } = true;
}
