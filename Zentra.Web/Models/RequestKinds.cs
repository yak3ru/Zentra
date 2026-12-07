using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public static class RequestKinds
{
    public const string Leave = "Leave", Overtime = "Overtime", Undertime = "Undertime";
    public static readonly string[] All = [Leave, Overtime, Undertime];
}
