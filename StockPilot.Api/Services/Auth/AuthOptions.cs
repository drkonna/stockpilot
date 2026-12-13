using System.ComponentModel.DataAnnotations;

namespace StockPilot.Api.Services.Auth;

public class AuthOptions
{
    public const string SectionName = "Auth";

    // Every rotation issues a new token with a fresh lifetime, so an active user stays signed in.
    [Range(1, 365)]
    public int RefreshTokenDays { get; init; } = 30;

    // Two browser tabs can refresh with the same cookie at almost the same moment.
    // A token used less than this long ago is tolerated instead of being treated as theft.
    [Range(0, 120)]
    public int RefreshGraceSeconds { get; init; } = 10;

    [Required]
    public string RefreshCookieName { get; init; } = "refresh_token";

    // The path the BROWSER sees (after the Vite proxy / Render rewrite adds "/api"),
    // not the path inside the API.
    [Required]
    public string RefreshCookiePath { get; init; } = "/api/auth";

    // Secure cookies are only sent over HTTPS, so local development (plain http) switches this off.
    public bool RefreshCookieSecure { get; init; } = true;
}