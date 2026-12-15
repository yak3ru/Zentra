
using System.Data;
using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;

namespace Zentra.Web.Services;

public class WriteGate(ApplicationDbContext db, ILogger<WriteGate> logger)
{
    public async Task<T> Run<T>(Func<Task<T>> work)
    {
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted
        );

        try
        {
            // An UPDATE acquires an InnoDB exclusive lock until commit/rollback.
            var locked = await db.Database.ExecuteSqlRawAsync(
                "UPDATE SystemLocks SET Revision = Revision + 1 WHERE LockId = 1"
            );

            if (locked != 1)
            {
                throw new InvalidOperationException(
                    "Database lock row missing. Import schema.sql."
                );
            }

            db.ChangeTracker.Clear();

            var result = await work();

            await db.SaveChangesAsync();
            await tx.CommitAsync();

            return result;
        }
        catch
        {
            try
            {
                await tx.RollbackAsync();
            }
            catch (Exception rollbackError)
            {
                logger.LogError(rollbackError, "Transaction rollback failed.");
            }
            finally
            {
                db.ChangeTracker.Clear();
            }

            throw;
        }
    }

    public async Task<User> Actor(int id, string stamp, string role)
    {
        var u = await db.Users
            .SingleOrDefaultAsync(x => x.UserId == id);

        if (u is null ||
            !u.IsActive ||
            u.MustChangePassword ||
            u.SecurityStamp != stamp ||
            u.Role != role)
        {
            throw new AccessException();
        }

        return u;
    }
}
