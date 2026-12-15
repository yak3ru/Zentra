
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;
using Zentra.Web.ViewModels;

namespace Zentra.Web.Services;

public class AccountService(
    ApplicationDbContext db,
    WriteGate gate,
    IPasswordHasher<User> hasher,
    PortalAccess access)
{
    // Dummy hash keeps unknown-account failures on the password verification path.
    private static readonly string Dummy = new PasswordHasher<User>()
        .HashPassword(new User(), Guid.NewGuid().ToString());

    public Task<User?> Login(LoginForm form) => gate.Run<User?>(async () =>
    {
        var key = form.PersonnelId.Trim().ToUpperInvariant();

        var u = await db.Users
            .Include(x => x.Employee)
            .SingleOrDefaultAsync(x => x.PersonnelId == key);

        if (u is null)
        {
            hasher.VerifyHashedPassword(new User(), Dummy, form.Password);
            return null;
        }

        if (u.LockoutUntilUtc > DateTime.UtcNow)
        {
            return null;
        }

        if (u.LockoutUntilUtc != null)
        {
            u.LockoutUntilUtc = null;
            u.FailedLoginCount = 0;
        }

        var verified = hasher.VerifyHashedPassword(
            u,
            u.PasswordHash,
            form.Password
        );

        if (verified == PasswordVerificationResult.Failed ||
            !u.IsActive ||
            u.Role != form.Role ||
            (u.Role == Roles.Employee &&
             u.Employee?.EmploymentStatus != "Active"))
        {
            if (u.IsActive && ++u.FailedLoginCount >= 5)
            {
                u.LockoutUntilUtc = DateTime.UtcNow.AddMinutes(15);
            }

            return null;
        }

        u.FailedLoginCount = 0;
        u.LockoutUntilUtc = null;

        if (verified == PasswordVerificationResult.SuccessRehashNeeded)
        {
            u.PasswordHash = hasher.HashPassword(u, form.Password);
        }

        return u;
    });

    public Task<User> ChangePassword(PasswordForm form) => gate.Run(async () =>
    {
        Rules.Password(form.NewPassword, form.ConfirmPassword);

        var u = await db.Users
            .SingleOrDefaultAsync(x => x.UserId == access.Id);

        if (u is null ||
            !u.IsActive ||
            u.SecurityStamp != access.Stamp ||
            u.Role != access.Role)
        {
            throw new AccessException();
        }

        if (hasher.VerifyHashedPassword(
                u,
                u.PasswordHash,
                form.CurrentPassword
            ) == PasswordVerificationResult.Failed)
        {
            throw new RuleException("Current password is incorrect.");
        }

        if (form.CurrentPassword == form.NewPassword ||
            form.NewPassword == Rules.TemporaryPassword(u.PersonnelId))
        {
            throw new RuleException(
                "Choose a different password that is not the temporary password."
            );
        }

        u.PasswordHash = hasher.HashPassword(u, form.NewPassword);
        u.MustChangePassword = false;
        u.SecurityStamp = Guid.NewGuid().ToString("N");
        u.FailedLoginCount = 0;
        u.LockoutUntilUtc = null;

        db.AuditRecords.Add(new()
        {
            ActorUserId = u.UserId,
            Action = "Password changed",
            Target = u.PersonnelId,
            Detail = "Account holder changed password."
        });

        return u;
    });
}
