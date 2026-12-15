using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public class Department
{
    public int DepartmentId { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    public int? ManagerUserId { get; set; }

    public User? Manager { get; set; }

    public bool IsActive { get; set; } = true;

    public List<Employee> Employees { get; set; } = [];
}
