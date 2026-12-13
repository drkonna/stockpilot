using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StockPilot.Api.Data;
using StockPilot.Api.Models;
using StockPilot.Api.Services.Auth;

namespace StockPilot.Api.Tests;

public class RefreshTokenServiceTests
{
    // xUnit creates a new instance of this class for every test, so every test gets its own database.
    private readonly string _dbName = Guid.NewGuid().ToString();
    private readonly User _user;

    public RefreshTokenServiceTests()
    {
        using var db = NewDb();
        _user = new User { Email = "user@test.gr", PasswordHash = "x" };
        db.Users.Add(_user);
        db.SaveChanges();
    }

    private AppDbContext NewDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_dbName).Options);

    private static RefreshTokenService NewService(AppDbContext db, int graceSeconds = 10) =>
        new(db,
            Options.Create(new AuthOptions { RefreshTokenDays = 30, RefreshGraceSeconds = graceSeconds }),
            NullLogger<RefreshTokenService>.Instance);

    // Every call below uses a fresh context, like every HTTP request gets its own scoped one.
    private async Task<IssuedRefreshToken> Issue()
    {
        using var db = NewDb();
        return await NewService(db).IssueAsync(_user);
    }

    private async Task<RefreshResult> Rotate(string token, int graceSeconds = 10)
    {
        using var db = NewDb();
        return await NewService(db, graceSeconds).RotateAsync(token);
    }

    private async Task Revoke(string token)
    {
        using var db = NewDb();
        await NewService(db).RevokeAsync(token);
    }

    private async Task<List<RefreshToken>> Rows()
    {
        using var db = NewDb();
        return await db.RefreshTokens.AsNoTracking().OrderBy(t => t.Id).ToListAsync();
    }

    // Time travel without a fake clock: rewrite a row as if it had been used or created earlier.
    private async Task Edit(int rowId, Action<RefreshToken> change)
    {
        using var db = NewDb();
        var row = await db.RefreshTokens.SingleAsync(t => t.Id == rowId);
        change(row);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Issue_stores_only_a_hash_of_the_token()
    {
        var issued = await Issue();

        var row = Assert.Single(await Rows());
        Assert.NotEqual(issued.Token, row.TokenHash);   // the raw token is never stored
        Assert.Equal(64, row.TokenHash.Length);         // hex of a SHA-256 hash
        Assert.Equal(_user.Id, row.UserId);
        Assert.Equal(issued.ExpiresAt, row.ExpiresAt);  // cookie lifetime and database agree
        Assert.Null(row.UsedAt);
        Assert.Null(row.RevokedAt);
    }

    [Fact]
    public async Task Every_login_starts_its_own_family()
    {
        await Issue();
        await Issue();

        var rows = await Rows();
        Assert.NotEqual(rows[0].FamilyId, rows[1].FamilyId);
    }

    [Fact]
    public async Task Rotate_exchanges_a_valid_token_for_a_new_one_in_the_same_family()
    {
        var first = await Issue();

        var result = await Rotate(first.Token);

        Assert.Equal(RefreshStatus.Rotated, result.Status);
        Assert.Equal(_user.Id, result.User!.Id);
        Assert.NotEqual(first.Token, result.NewToken!.Token);

        var rows = await Rows();
        Assert.Equal(2, rows.Count);
        Assert.NotNull(rows[0].UsedAt);   // the old one is spent...
        Assert.Null(rows[1].UsedAt);      // ...the new one is fresh
        Assert.Equal(rows[0].FamilyId, rows[1].FamilyId);
    }

    [Fact]
    public async Task Rotated_tokens_can_be_rotated_again()
    {
        var first = await Issue();
        var second = (await Rotate(first.Token)).NewToken!;

        var result = await Rotate(second.Token);

        Assert.Equal(RefreshStatus.Rotated, result.Status);
        Assert.Equal(3, (await Rows()).Count);
    }

    [Fact]
    public async Task Rotate_rejects_an_unknown_token()
    {
        var result = await Rotate("not-a-real-token");

        Assert.Equal(RefreshStatus.Invalid, result.Status);
        Assert.Empty(await Rows());
    }

    [Fact]
    public async Task Rotate_rejects_an_expired_token()
    {
        var issued = await Issue();
        var row = Assert.Single(await Rows());
        await Edit(row.Id, r => r.ExpiresAt = DateTime.UtcNow.AddMinutes(-1));

        var result = await Rotate(issued.Token);

        Assert.Equal(RefreshStatus.Invalid, result.Status);
        Assert.Single(await Rows());   // nothing new was issued
    }

    [Fact]
    public async Task A_second_use_inside_the_grace_window_returns_the_user_without_rotating_again()
    {
        var first = await Issue();
        await Rotate(first.Token);

        var result = await Rotate(first.Token);

        Assert.Equal(RefreshStatus.GraceReplay, result.Status);
        Assert.Equal(_user.Id, result.User!.Id);
        Assert.Null(result.NewToken);
        Assert.Equal(2, (await Rows()).Count);   // no third token
    }

    [Theory]
    [InlineData(5, 10, RefreshStatus.GraceReplay)]    // spent 5 s ago, window 10 s: a second tab
    [InlineData(15, 10, RefreshStatus.Invalid)]       // spent 15 s ago, window 10 s: reuse
    [InlineData(15, 30, RefreshStatus.GraceReplay)]   // a longer window tolerates it
    public async Task The_grace_window_comes_from_the_options(int spentSecondsAgo, int graceSeconds, RefreshStatus expected)
    {
        var first = await Issue();
        await Rotate(first.Token);
        var spentRow = (await Rows())[0];
        await Edit(spentRow.Id, r => r.UsedAt = DateTime.UtcNow.AddSeconds(-spentSecondsAgo));

        var result = await Rotate(first.Token, graceSeconds);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.NewToken);
    }

    [Fact]
    public async Task Reusing_a_spent_token_after_the_grace_window_revokes_the_whole_family()
    {
        var first = await Issue();
        var second = (await Rotate(first.Token)).NewToken!;
        var spentRow = (await Rows())[0];
        await Edit(spentRow.Id, r => r.UsedAt = DateTime.UtcNow.AddMinutes(-1));

        var reuse = await Rotate(first.Token);

        Assert.Equal(RefreshStatus.Invalid, reuse.Status);
        Assert.All(await Rows(), r => Assert.NotNull(r.RevokedAt));
        // The legitimate child dies too: whoever holds it, thief or owner, has to log in again.
        Assert.Equal(RefreshStatus.Invalid, (await Rotate(second.Token)).Status);
    }

    [Fact]
    public async Task Revoke_kills_every_token_of_the_family()
    {
        var first = await Issue();
        var second = (await Rotate(first.Token)).NewToken!;

        await Revoke(second.Token);

        Assert.All(await Rows(), r => Assert.NotNull(r.RevokedAt));
        Assert.Equal(RefreshStatus.Invalid, (await Rotate(second.Token)).Status);
    }

    [Fact]
    public async Task Revoke_with_an_unknown_token_does_nothing()
    {
        await Revoke("not-a-real-token");   // must not throw: logout is idempotent

        Assert.Empty(await Rows());
    }

    [Fact]
    public async Task Revoke_leaves_other_sessions_alone()
    {
        var laptop = await Issue();
        var phone = await Issue();

        await Revoke(laptop.Token);

        Assert.Equal(RefreshStatus.Invalid, (await Rotate(laptop.Token)).Status);
        Assert.Equal(RefreshStatus.Rotated, (await Rotate(phone.Token)).Status);
    }
}