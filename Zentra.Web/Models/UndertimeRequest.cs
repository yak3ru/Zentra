using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public class UndertimeRequest
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int RequestId { get; set; }

    public WorkforceRequest Request { get; set; } = null!;

    [Column(TypeName = "date")]
    public DateTime WorkDate { get; set; }

    [Column(TypeName = "time")]
    public TimeSpan RequestedDeparture { get; set; }

    [Column(TypeName = "time")]
    public TimeSpan ScheduledEnd { get; set; }

    public int DurationMinutes { get; set; }
}
