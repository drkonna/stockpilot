using System.ComponentModel.DataAnnotations;

namespace StockPilot.Api.Services.Email;

public enum EmailProvider
{
    Log,     // writes the email to the log only: local development and tests
    Resend   // sends it through Resend's HTTP API (https, port 443: allowed on Render's free plan)
}

public class EmailOptions
{
    public const string SectionName = "Email";

    public EmailProvider Provider { get; init; } = EmailProvider.Log;

    // "Name <address>". In Resend's sandbox only onboarding@resend.dev may be used.
    [Required]
    public string From { get; init; } = "StockPilot <onboarding@resend.dev>";

    // Secret: only in user-secrets (local) and Render environment variables, never in appsettings.
    public string? ApiKey { get; init; }

    // When set, EVERY email goes to this address instead of its real recipient.
    // Resend's sandbox only delivers to the account owner's own address, so in sandbox mode
    // this keeps the whole flow working (and visible) instead of failing for every other user.
    [EmailAddress]
    public string? RedirectAllTo { get; init; }

    // Resend without a key cannot send. The app still starts, but email notifications stay off
    // (the low-stock monitor logs a warning at startup). Alerts keep being tracked meanwhile.
    public bool IsEnabled => Provider == EmailProvider.Log || !string.IsNullOrWhiteSpace(ApiKey);
}
