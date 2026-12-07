using System.ComponentModel.DataAnnotations;
using Zentra.Web.Models;
namespace Zentra.Web.ViewModels;
public class LoginForm
{
    [Required, StringLength(30)] public string PersonnelId { get; set; }="";
    [Required, StringLength(128), DataType(DataType.Password)] public string Password { get; set; }="";
    [Required] public string Role { get; set; }=Roles.Employee;
}
public class PasswordForm
{
    [Required, StringLength(128), DataType(DataType.Password)] public string CurrentPassword { get; set; }="";
    [Required, StringLength(128,MinimumLength=12), DataType(DataType.Password)] public string NewPassword { get; set; }="";
    [Required, Compare(nameof(NewPassword)), DataType(DataType.Password)] public string ConfirmPassword { get; set; }="";
}
public class RequestForm
{
    public int Id { get; set; }
    public int Version { get; set; }
    [Required] public string Kind { get; set; }=RequestKinds.Leave;
    public int? LeaveTypeId { get; set; }
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
    public string? WorkDate { get; set; }
    public string? StartTime { get; set; }
    public string? EndTime { get; set; }
    [Required, StringLength(500)] public string Reason { get; set; }="";
}
public class DecisionForm
{
    public int Id { get; set; }
    public int Version { get; set; }
    [Required] public string Decision { get; set; }="";
    [StringLength(500)] public string? Comment { get; set; }
}
public class EmployeeForm
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string PersonnelId { get; set; }="";
    [Required, StringLength(80)] public string FirstName { get; set; }="";
    [Required, StringLength(80)] public string LastName { get; set; }="";
    [Range(1,int.MaxValue)] public int DepartmentId { get; set; }
    [Required] public string DateHired { get; set; }="";
    public string? DateOfBirth { get; set; }
    [StringLength(30)] public string? Sex { get; set; }
    public bool IsActive { get; set; }=true;
    [StringLength(128)] public string? Password { get; set; }
    [StringLength(128)] public string? ConfirmPassword { get; set; }
}
public class AccountForm
{
    public int Id { get; set; }
    [Required, StringLength(30)] public string PersonnelId { get; set; }="";
    [Required, StringLength(160)] public string DisplayName { get; set; }="";
    [Required] public string Role { get; set; }=Roles.Manager;
    public bool IsActive { get; set; }=true;
    [StringLength(128)] public string? Password { get; set; }
    [StringLength(128)] public string? ConfirmPassword { get; set; }
}
public class ResetForm
{
    public int Id { get; set; }
    [Required, StringLength(128,MinimumLength=12)] public string Password { get; set; }="";
    [Required, Compare(nameof(Password))] public string ConfirmPassword { get; set; }="";
}
public class DepartmentForm
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; }="";
    public int? ManagerUserId { get; set; }
    public bool IsActive { get; set; }=true;
}
public class LeaveTypeForm
{
    public int Id { get; set; }
    [Required, StringLength(80)] public string Name { get; set; }="";
    [StringLength(255)] public string? Description { get; set; }
    public bool IsBalanceLimited { get; set; }=true;
    public bool IsActive { get; set; }=true;
}
public class BalanceForm
{
    public int Id { get; set; }
    public int Version { get; set; }
    [Range(1,int.MaxValue)] public int EmployeeId { get; set; }
    [Range(1,int.MaxValue)] public int LeaveTypeId { get; set; }
    [Range(1900,2100)] public int LeaveYear { get; set; }=2026;
    [Range(typeof(decimal),"0","9999.99")] public decimal EntitlementDays { get; set; }
    [Range(typeof(decimal),"-9999.99","9999.99")] public decimal AdjustmentDays { get; set; }
    [StringLength(500)] public string? Reason { get; set; }
}
