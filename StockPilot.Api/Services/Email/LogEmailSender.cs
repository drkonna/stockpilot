namespace StockPilot.Api.Services.Email;

// Sends nothing: it only logs what WOULD have been sent. Used in development and tests.
public class LogEmailSender(ILogger<LogEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        logger.LogInformation("[email not sent: log-only sender] To: {To} | Subject: {Subject}",
            message.To, message.Subject);
        return Task.CompletedTask;
    }
}
