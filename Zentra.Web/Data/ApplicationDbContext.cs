using Microsoft.EntityFrameworkCore;
using Zentra.Web.Models;

namespace Zentra.Web.Data;

public class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options
) : DbContext(options)
{
    // Database Tables
    public DbSet<User> Users => Set<User>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<WorkforceRequest> Requests => Set<WorkforceRequest>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<OvertimeRequest> OvertimeRequests => Set<OvertimeRequest>();
    public DbSet<UndertimeRequest> UndertimeRequests => Set<UndertimeRequest>();
    public DbSet<RequestHistory> RequestHistory => Set<RequestHistory>();
    public DbSet<AuditRecord> AuditRecords => Set<AuditRecord>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // User Configuration
        builder.Entity<User>()
            .HasIndex(u => u.PersonnelId)
            .IsUnique();

        // Department Configuration
        builder.Entity<Department>()
            .HasIndex(d => d.Name)
            .IsUnique();

        builder.Entity<Department>()
            .HasOne(d => d.Manager)
            .WithMany()
            .HasForeignKey(d => d.ManagerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Employee Configuration
        builder.Entity<Employee>()
            .HasOne(e => e.User)
            .WithOne(u => u.Employee)
            .HasForeignKey<Employee>(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Employee>()
            .HasOne(e => e.Department)
            .WithMany(d => d.Employees)
            .HasForeignKey(e => e.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Leave Type Configuration
        builder.Entity<LeaveType>()
            .HasIndex(t => t.Name)
            .IsUnique();

        // Leave Balance Configuration
        builder.Entity<LeaveBalance>()
            .HasIndex(b => new
            {
                b.EmployeeId,
                b.LeaveTypeId,
                b.LeaveYear
            })
            .IsUnique();

        builder.Entity<LeaveBalance>()
            .HasOne(b => b.Employee)
            .WithMany()
            .HasForeignKey(b => b.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<LeaveBalance>()
            .HasOne(b => b.LeaveType)
            .WithMany()
            .HasForeignKey(b => b.LeaveTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Workforce Request Configuration
        builder.Entity<WorkforceRequest>()
            .ToTable("Requests");

        builder.Entity<WorkforceRequest>()
            .HasIndex(r => new
            {
                r.EmployeeId,
                r.Status,
                r.SubmittedAtUtc
            });

        builder.Entity<WorkforceRequest>()
            .HasIndex(r => new
            {
                r.Status,
                r.SubmittedAtUtc
            });

        builder.Entity<WorkforceRequest>()
            .HasOne(r => r.Employee)
            .WithMany()
            .HasForeignKey(r => r.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<WorkforceRequest>()
            .HasOne(r => r.Reviewer)
            .WithMany()
            .HasForeignKey(r => r.ReviewerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Leave Request Configuration
        builder.Entity<WorkforceRequest>()
            .HasOne(r => r.Leave)
            .WithOne(l => l.Request)
            .HasForeignKey<LeaveRequest>(l => l.RequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<LeaveRequest>()
            .HasOne(l => l.LeaveType)
            .WithMany()
            .HasForeignKey(l => l.LeaveTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Overtime Request Configuration
        builder.Entity<WorkforceRequest>()
            .HasOne(r => r.Overtime)
            .WithOne(o => o.Request)
            .HasForeignKey<OvertimeRequest>(o => o.RequestId)
            .OnDelete(DeleteBehavior.Restrict);

        // Undertime Request Configuration
        builder.Entity<WorkforceRequest>()
            .HasOne(r => r.Undertime)
            .WithOne(u => u.Request)
            .HasForeignKey<UndertimeRequest>(u => u.RequestId)
            .OnDelete(DeleteBehavior.Restrict);

        // Request History Configuration
        builder.Entity<RequestHistory>()
            .ToTable("RequestHistory");

        builder.Entity<RequestHistory>()
            .HasOne(h => h.Request)
            .WithMany(r => r.History)
            .HasForeignKey(h => h.RequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<RequestHistory>()
            .HasOne(h => h.Actor)
            .WithMany()
            .HasForeignKey(h => h.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<RequestHistory>()
            .HasIndex(h => new
            {
                h.RequestId,
                h.OccurredAtUtc
            });

        // Audit Record Configuration
        builder.Entity<AuditRecord>()
            .HasOne(a => a.Actor)
            .WithMany()
            .HasForeignKey(a => a.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}