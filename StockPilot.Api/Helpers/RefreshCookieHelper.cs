using StockPilot.Api.Services.Auth;

namespace StockPilot.Api.Helpers;

public static class RefreshCookieHelper
{
    public static void Set(HttpResponse response, AuthOptions options, IssuedRefreshToken token) =>
        response.Cookies.Append(options.RefreshCookieName, token.Token, Build(options, token.ExpiresAt));

    // Deleting a cookie means sending it again with a date in the past. Name AND Path must match the original,
    // otherwise the browser treats it as a different cookie and keeps the old one.
    public static void Clear(HttpResponse response, AuthOptions options) =>
        response.Cookies.Delete(options.RefreshCookieName, Build(options, null));

    private static CookieOptions Build(AuthOptions options, DateTime? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = options.RefreshCookieSecure,
        SameSite = SameSiteMode.Strict,
        Path = options.RefreshCookiePath,
        // No Domain on purpose: a host-only cookie is only sent back to the exact host that set it.
        Expires = expiresAt is { } e ? new DateTimeOffset(DateTime.SpecifyKind(e, DateTimeKind.Utc)) : null
    };
}