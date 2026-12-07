using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Zentra.Web.Models;

public class Employee
{
    // Employee Information
    public int EmployeeId { get; set; }

    [Required]
    [MaxLength(80)]
    public string FirstName { get; set; } = "";

    [Required]
    [MaxLength(80)]
    public string LastName { get; set; } = "";

    [Column(TypeName = "date")]
    public DateTime? DateOfBirth { get; set; }

    [MaxLength(30)]
    public string? Sex { get; set; }

    // Employment Information
    [Column(TypeName = "date")]
    public DateTime DateHired { get; set; }

    [Required]
    [MaxLength(20)]
    public string EmploymentStatus { get; set; } = "Active";

    // User Relationship
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    // Department Relationship
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    // Computed Property
    [NotMapped]
    public string FullName => FirstName + " " + LastName;
}