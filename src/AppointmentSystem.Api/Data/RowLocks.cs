using Microsoft.EntityFrameworkCore;

namespace AppointmentSystem.Api.Data;

/// <summary>
/// Pessimistic row locks used to serialise bookings (decision D-07).
///
/// UPDLOCK: take an update lock instead of a shared lock. Only one transaction can hold an update lock
/// on a row, so a second transaction asking for the same lock waits until the first commits or rolls back.
/// ROWLOCK: lock just this row, not a page or the table, so other staff members are not blocked.
///
/// The lock is held until the end of the current transaction. Without a transaction it would be
/// released immediately and protect nothing, so these methods refuse to run outside one.
/// </summary>
public static class RowLocks
{
    /// <summary>Lock order is always: customer (user) first, then staff. See D-13.</summary>
    public static async Task<bool> LockUserAsync(this AppDbContext db, int userId, CancellationToken ct)
    {
        EnsureTransaction(db);
        var rows = await db.Database
            .SqlQuery<int>($"SELECT Id AS [Value] FROM Users WITH (UPDLOCK, ROWLOCK) WHERE Id = {userId}")
            .ToListAsync(ct);
        return rows.Count == 1;
    }

    public static async Task<bool> LockStaffAsync(this AppDbContext db, int staffId, CancellationToken ct)
    {
        EnsureTransaction(db);
        var rows = await db.Database
            .SqlQuery<int>($"SELECT Id AS [Value] FROM Staff WITH (UPDLOCK, ROWLOCK) WHERE Id = {staffId}")
            .ToListAsync(ct);
        return rows.Count == 1;
    }

    private static void EnsureTransaction(AppDbContext db)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Row locks must be taken inside a transaction.");
        }
    }
}
