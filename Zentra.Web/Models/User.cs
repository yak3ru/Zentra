using System.ComponentModel.DataAnnotations;

namespace Zentra.Web.Models;

public class User
{
    // Account Information
    public int UserId { get; set; }

    [Required]
    [MaxLength(30)]
    public string PersonnelId { get; set; } = "";

    [Required]
    [MaxLength(160)]
    public string DisplayName { get; set; } = "";

    [Required]
    [MaxLength(20)]
    public string Role { get; set; } = Roles.Employee;

    public bool IsActive { get; set; } = true;

    // Password and Security
    [Required]
    [MaxLength(512)]
    public string PasswordHash { get; set; } = "";

    public bool MustChangePassword { get; set; }

    [Required]
    [MaxLength(64)]
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");

    // Login Protection
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutUntilUtc { get; set; }

    // Account Creation
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // Relationship
    public Employee? Employee { get; set; }
}