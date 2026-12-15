using System.Net.Http.Headers;
using Microsoft.Extensions.Options;

namespace StockPilot.Api.Services.Email;

public class EmailSendException(string message) : Exception(message);

// Resend's API is one HTTPS call: POST /emails with a JSON body and "Authorization: Bearer <api key>".
// We use a plain HttpClient instead of Resend's SDK, so nothing is hidden: this IS the whole integration.
// The HttpClient comes from IHttpClientFactory (a "typed client"), which already sets BaseAddress and Timeout.
public class ResendEmailSender(HttpClient http, IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var o = options.Value;

        var to = message.To;
        var subject = message.Subject;
        if (!string.IsNullOrWhiteSpace(o.RedirectAllTo))
        {
            // Keep the real recipient visible, so a redirected email still shows who it was meant for.
            subject = $"[για: {message.To}] {message.Subject}";
            to = o.RedirectAllTo;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "emails")
        {
            // Resend expects lowercase keys: from, to, subject, html.
            Content = JsonContent.Create(new { from = o.From, to = new[] { to }, subject, html = message.Html })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.ApiKey);

        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            // Resend explains the problem in the body (e.g. 403 when the sandbox is used for another address).
            // It never contains our API key, so it is safe to log.
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new EmailSendException($"Resend returned {(int)response.StatusCode}: {body}");
        }
    }
}
