using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StockPilot.Api.Data;
using StockPilot.Api.Models;

namespace StockPilot.Api.Services.Auth;

// The raw token only ever travels back to the caller (it ends up in the cookie). The database keeps its hash.
public record IssuedRefreshToken(string Token, DateTime ExpiresAt);

public enum RefreshStatus
{
    Rotated,      // valid token: it was exchanged for a new one
    GraceReplay,  // spent a moment ago (second tab): new access token, but no new refresh token
    Invalid       // unknown, expired, revoked or reused: the user must log in again
}

public record RefreshResult(RefreshStatus Status, User? User = null, IssuedRefreshToken? NewToken = null);

public interface IRefreshTokenService
{
    Task<IssuedRefreshToken> IssueAsync(User user, CancellationToken ct = default);
    Task<RefreshResult> RotateAsync(string rawToken, CancellationToken ct = default);
    Task RevokeAsync(string rawToken, CancellationToken ct = default);
}

public class RefreshTokenService : IRefreshTokenService
{
    private readonly AppDbContext _db;
    private readonly AuthOptions _options;
    private readonly ILogger<RefreshTokenService> _logger;

    public RefreshTokenService(AppDbContext db, IOptions<AuthOptions> options, ILogger<RefreshTokenService> logger)
    {
        _db = db;
        _options = options.Value;
        _logger = logger;
    }

    // Login: a brand-new family.
    public async Task<IssuedRefreshToken> IssueAsync(User user, CancellationToken ct = default)
    {
        var issued = AddNewToken(user.Id, Guid.NewGuid());
        await _db.SaveChangesAsync(ct);
        return issued;
    }

    public async Task<RefreshResult> RotateAsync(string rawToken, CancellationToken ct = default)
    {
        var hash = Hash(rawToken);
        var stored = await _db.RefreshTokens
            .Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == hash, ct);

        var now = DateTime.UtcNow;
        if (stored is null || stored.User is null)
            return new RefreshResult(RefreshStatus.Invalid);
        if (stored.RevokedAt is not null || stored.ExpiresAt <= now)
            return new RefreshResult(RefreshStatus.Invalid);

        if (stored.UsedAt is { } usedAt)
        {
            // Spent already. Just now = a second tab racing the first one: let it through, but do not rotate again.
            if (now - usedAt <= TimeSpan.FromSeconds(_options.RefreshGraceSeconds))
                return new RefreshResult(RefreshStatus.GraceReplay, stored.User);

            // Later = someone is replaying an old token. Kill the whole session, the thief's copy and the owner's.
            _logger.LogWarning(
                "Refresh token reuse detected for user {UserId}; revoking family {FamilyId}.",
                stored.UserId, stored.FamilyId);
            await RevokeFamilyAsync(stored.FamilyId, now, ct);
            return new RefreshResult(RefreshStatus.Invalid);
        }

        // Normal case: spend this token and issue its successor in the same family.
        // One SaveChanges = one transaction, so we never end up with "old spent, new missing".
        stored.UsedAt = now;
        var next = AddNewToken(stored.UserId, stored.FamilyId);
        await _db.SaveChangesAsync(ct);
        return new RefreshResult(RefreshStatus.Rotated, stored.User, next);
    }

    // Logout: revoking one token revokes its whole family. An unknown token is not an error (logout is idempotent).
    public async Task RevokeAsync(string rawToken, CancellationToken ct = default)
    {
        var hash = Hash(rawToken);
        var familyId = await _db.RefreshTokens
            .Where(t => t.TokenHash == hash)
            .Select(t => (Guid?)t.FamilyId)
            .SingleOrDefaultAsync(ct);

        if (familyId is { } id)
            await RevokeFamilyAsync(id, DateTime.UtcNow, ct);
    }

    private async Task RevokeFamilyAsync(Guid familyId, DateTime now, CancellationToken ct)
    {
        var family = await _db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var token in family)
            token.RevokedAt = now;

        await _db.SaveChangesAsync(ct);
    }

    private IssuedRefreshToken AddNewToken(int userId, Guid familyId)
    {
        // 32 random bytes = 256 bits, from the operating system's cryptographic generator.
        var raw = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var now = DateTime.UtcNow;
        var expiresAt = now.AddDays(_options.RefreshTokenDays);

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(raw),
            FamilyId = familyId,
            CreatedAt = now,
            ExpiresAt = expiresAt
        });

        return new IssuedRefreshToken(raw, expiresAt);
    }

    // Lowercase hex of SHA-256 = exactly 64 characters, which is the column size we chose.
    private static string Hash(string rawToken) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}