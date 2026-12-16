using System.ComponentModel.DataAnnotations;

namespace StockPilot.Api.Services.Auth;

public class RefreshTokenPurgeOptions
{
    public const string SectionName = "RefreshTokenPurge";

    public bool Enabled { get; init; } = true;

    // The purge also runs once at every startup. On Render's free plan the instance sleeps when idle,
    // so the startup run is what actually happens most of the time; the timer covers long uptimes.
    [Range(1, 168)]
    public int IntervalHours { get; init; } = 24;

    // Expired rows are kept this long, as a short history ("why was I logged out on Monday?").
    [Range(0, 365)]
    public int RetentionDays { get; init; } = 7;
}
