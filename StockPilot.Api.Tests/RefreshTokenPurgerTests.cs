using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StockPilot.Api.Data;
using StockPilot.Api.Models;
using StockPilot.Api.Services.Auth;

namespace StockPilot.Api.Tests;

public class RefreshTokenPurgerTests
{
    private const int RetentionDays = 7;

    private readonly string _dbName = Guid.NewGuid().ToString();
    private readonly int _userId;

    public RefreshTokenPurgerTests()
    {
        using var db = NewDb();
        var user = new User { Email = "user@test.gr", PasswordHash = "x" };
        db.Users.Add(user);
        db.SaveChanges();
        _userId = user.Id;
    }

    private AppDbContext NewDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_dbName).Options);

    // A row whose ExpiresAt is "now + days" (negative = already expired that many days ago).
    private async Task<int> AddToken(double expiresInDays, bool used = false)
    {
        using var db = NewDb();
        var token = new RefreshToken
        {
            UserId = _userId,
            TokenHash = Guid.NewGuid().ToString("N"),
            FamilyId = Guid.NewGuid(),
            ExpiresAt = DateTime.UtcNow.AddDays(expiresInDays),
            UsedAt = used ? DateTime.UtcNow.AddDays(-1) : null
        };
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();
        return token.Id;
    }

    private async Task<int> Purge()
    {
        using var db = NewDb();
        return await new RefreshTokenPurger(db, Options.Create(new RefreshTokenPurgeOptions { RetentionDays = RetentionDays }))
            .PurgeAsync();
    }

    private async Task<List<int>> RowIds()
    {
        using var db = NewDb();
        return await db.RefreshTokens.Select(t => t.Id).OrderBy(id => id).ToListAsync();
    }

    [Fact]
    public async Task Deletes_a_token_that_expired_longer_ago_than_the_retention()
    {
        await AddToken(expiresInDays: -(RetentionDays + 1));

        var deleted = await Purge();

        Assert.Equal(1, deleted);
        Assert.Empty(await RowIds());
    }

    [Fact]
    public async Task Keeps_a_token_that_expired_within_the_retention()
    {
        var id = await AddToken(expiresInDays: -(RetentionDays - 1));

        var deleted = await Purge();

        Assert.Equal(0, deleted);
        Assert.Equal([id], await RowIds());
    }

    [Fact]
    public async Task Keeps_live_and_used_but_unexpired_tokens()
    {
        var live = await AddToken(expiresInDays: 20);
        var usedNotExpired = await AddToken(expiresInDays: 20, used: true);

        var deleted = await Purge();

        Assert.Equal(0, deleted);
        Assert.Equal([live, usedNotExpired], await RowIds());
    }

    // The security rule: purging must not weaken reuse detection.
    [Fact]
    public async Task After_a_purge_a_replayed_used_token_still_revokes_its_family()
    {
        var options = Options.Create(new AuthOptions { RefreshTokenDays = 30, RefreshGraceSeconds = 0 });
        RefreshTokenService Service(AppDbContext db) => new(db, options, NullLogger<RefreshTokenService>.Instance);

        IssuedRefreshToken first;
        using (var db = NewDb())
        {
            var user = await db.Users.SingleAsync(u => u.Id == _userId);
            first = await Service(db).IssueAsync(user);
        }
        using (var db = NewDb())
        {
            await Service(db).RotateAsync(first.Token);   // "first" is now used; its successor is live
        }

        await Purge();

        RefreshResult replay;
        using (var db = NewDb())
        {
            replay = await Service(db).RotateAsync(first.Token);   // the old token comes back
        }

        Assert.Equal(RefreshStatus.Invalid, replay.Status);
        using var check = NewDb();
        var family = await check.RefreshTokens.AsNoTracking().ToListAsync();
        Assert.Equal(2, family.Count);                       // the purge kept both rows...
        Assert.All(family, t => Assert.NotNull(t.RevokedAt)); // ...so the whole family could be revoked
    }

    [Fact]
    public async Task Deletes_more_than_one_batch()
    {
        var count = RefreshTokenPurger.BatchSize * 2 + 500;
        using (var db = NewDb())
        {
            for (var i = 0; i < count; i++)
            {
                db.RefreshTokens.Add(new RefreshToken
                {
                    UserId = _userId,
                    TokenHash = Guid.NewGuid().ToString("N"),
                    FamilyId = Guid.NewGuid(),
                    ExpiresAt = DateTime.UtcNow.AddDays(-30)
                });
            }
            await db.SaveChangesAsync();
        }
        var keep = await AddToken(expiresInDays: 20);

        var deleted = await Purge();

        Assert.Equal(count, deleted);
        Assert.Equal([keep], await RowIds());
    }
}
