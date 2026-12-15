using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using StockPilot.Api.Services.Email;

namespace StockPilot.Api.Tests;

public class ResendEmailSenderTests
{
    // Stands in for the network: it records the request and answers with a fixed response.
    // HttpClient delegates the actual sending to a handler, so replacing the handler is enough.
    private class StubHandler(HttpStatusCode status, string body = "{}") : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            RequestBody = await request.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }

    private static ResendEmailSender Sender(StubHandler handler, string? redirectAllTo = null) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://api.resend.com/") },
            Options.Create(new EmailOptions
            {
                Provider = EmailProvider.Resend,
                From = "StockPilot <onboarding@resend.dev>",
                ApiKey = "test-key",
                RedirectAllTo = redirectAllTo
            }));

    [Fact]
    public async Task Posts_the_email_as_json_with_the_bearer_key()
    {
        var handler = new StubHandler(HttpStatusCode.OK);

        await Sender(handler).SendAsync(new EmailMessage("user@test.local", "Subject", "<p>Hi</p>"));

        Assert.Equal(HttpMethod.Post, handler.Request!.Method);
        Assert.Equal("https://api.resend.com/emails", handler.Request.RequestUri!.ToString());
        Assert.Equal("Bearer", handler.Request.Headers.Authorization!.Scheme);
        Assert.Equal("test-key", handler.Request.Headers.Authorization.Parameter);

        var json = JsonDocument.Parse(handler.RequestBody!).RootElement;
        Assert.Equal("StockPilot <onboarding@resend.dev>", json.GetProperty("from").GetString());
        Assert.Equal("user@test.local", json.GetProperty("to")[0].GetString());
        Assert.Equal("Subject", json.GetProperty("subject").GetString());
        Assert.Equal("<p>Hi</p>", json.GetProperty("html").GetString());
    }

    [Fact]
    public async Task Redirect_sends_to_the_redirect_address_and_keeps_the_real_recipient_in_the_subject()
    {
        var handler = new StubHandler(HttpStatusCode.OK);

        await Sender(handler, redirectAllTo: "me@test.local")
            .SendAsync(new EmailMessage("user@test.local", "Subject", "<p>Hi</p>"));

        var json = JsonDocument.Parse(handler.RequestBody!).RootElement;
        Assert.Equal("me@test.local", json.GetProperty("to")[0].GetString());
        Assert.Equal("[για: user@test.local] Subject", json.GetProperty("subject").GetString());
    }

    [Fact]
    public async Task A_non_success_status_throws_with_the_reason()
    {
        var handler = new StubHandler(HttpStatusCode.Forbidden, "{\"message\":\"sandbox only\"}");

        var ex = await Assert.ThrowsAsync<EmailSendException>(() =>
            Sender(handler).SendAsync(new EmailMessage("user@test.local", "Subject", "<p>Hi</p>")));

        Assert.Contains("403", ex.Message);
        Assert.Contains("sandbox only", ex.Message);
    }
}
