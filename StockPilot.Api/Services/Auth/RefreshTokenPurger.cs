using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StockPilot.Api.Data;

namespace StockPilot.Api.Services.Auth;

// Deletes refresh-token rows that expired more than RetentionDays ago.
//
// Why only EXPIRED rows, and why that is safe: reuse detection needs old, USED tokens
// (a replayed used token revokes its whole family). But RefreshTokenService checks ExpiresAt
// BEFORE UsedAt, so an expired token is rejected as Invalid without any reuse check anyway.
// Deleting it changes nothing about how the API answers. A used token that has NOT expired
// is never touched here.
public class RefreshTokenPurger(AppDbContext db, IOptions<RefreshTokenPurgeOptions> options)
{
    // Small batches keep memory and each transaction small, even after a long time without a purge.
    public const int BatchSize = 1000;

    public async Task<int> PurgeAsync(CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-options.Value.RetentionDays);
        var deleted = 0;

        while (true)
        {
            // Not ExecuteDeleteAsync (one SQL DELETE): EF's InMemory provider cannot run it,
            // and our tests use InMemory. At this table's size, load-and-remove is fast enough.
            var batch = await db.RefreshTokens
                .Where(t => t.ExpiresAt < cutoff)
                .OrderBy(t => t.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0)
                break;

            db.RefreshTokens.RemoveRange(batch);
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();   // forget the deleted rows, so memory does not grow per batch
            deleted += batch.Count;

            if (batch.Count < BatchSize)
                break;
        }

        return deleted;
    }
}
