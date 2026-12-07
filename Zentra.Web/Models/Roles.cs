using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public static class Roles
{
    public const string Employee = "Employee", Manager = "Manager", Admin = "Admin";
    public static readonly string[] All = [Employee, Manager, Admin];
}
