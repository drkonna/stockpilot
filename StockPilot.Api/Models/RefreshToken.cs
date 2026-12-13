namespace StockPilot.Api.Models;

public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    // SHA-256 of the token. The token itself is never stored, so a database leak does not leak sessions.
    public string TokenHash { get; set; } = string.Empty;

    // All tokens created by rotating one login share a family, so a whole session can be revoked at once.
    public Guid FamilyId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }      // set when the token was exchanged for a new one
    public DateTime? RevokedAt { get; set; }   // set on logout, or for the whole family when reuse is detected
}