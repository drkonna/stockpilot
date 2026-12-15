namespace StockPilot.Api.Services.Email;

public record EmailMessage(string To, string Subject, string Html);

// The rest of the app only knows "send this email", never HOW it is sent.
// That is what lets us swap the log-only sender (dev, tests) for Resend (production) with a setting.
public interface IEmailSender
{
    // Throws when the email could not be sent, so the caller can decide to retry later.
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}
