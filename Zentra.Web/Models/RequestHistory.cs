using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public class RequestHistory
{
    [Key]
    public int HistoryId { get; set; }

    public int RequestId { get; set; }

    public WorkforceRequest Request { get; set; } = null!;

    public int ActorUserId { get; set; }

    public User Actor { get; set; } = null!;

    [Required, MaxLength(20)]
    public string Action { get; set; } = "";

    [MaxLength(20)]
    public string? FromStatus { get; set; }

    [Required, MaxLength(20)]
    public string ToStatus { get; set; } = "";

    [MaxLength(500)]
    public string? Comment { get; set; }

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}
