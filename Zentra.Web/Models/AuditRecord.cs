using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public class AuditRecord
{
    public int AuditRecordId { get; set; }

    public int ActorUserId { get; set; }

    public User Actor { get; set; } = null!;

    [Required, MaxLength(80)]
    public string Action { get; set; } = "";

    [Required, MaxLength(200)]
    public string Target { get; set; } = "";

    [Required, MaxLength(1000)]
    public string Detail { get; set; } = "";

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}
