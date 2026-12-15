using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StockPilot.Api.Data;
using StockPilot.Api.Models;
using StockPilot.Api.Services.Email;
using StockPilot.Api.Services.LowStock;

namespace StockPilot.Api.Tests;

public class LowStockNotifierTests
{
    // Records every email instead of sending it, and can be told to fail for one address.
    private class FakeEmailSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];
        public string? FailFor { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            if (message.To == FailFor)
                throw new EmailSendException("simulated failure");
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private readonly string _dbName = Guid.NewGuid().ToString();
    private readonly FakeEmailSender _email = new();
    private readonly int _athensId;
    private readonly int _patrasId;

    public LowStockNotifierTests()
    {
        using var db = NewDb();
        var athens = new Store { Name = "Athens", Code = "ATH" };
        var patras = new Store { Name = "Patras", Code = "PAT" };
        db.Stores.AddRange(athens, patras);
        db.Users.AddRange(
            new User { Email = "admin@test.local", Role = "Admin" },
            new User { Email = "athens@test.local", Role = "User", Store = athens },
            new User { Email = "patras@test.local", Role = "User", Store = patras });
        db.SaveChanges();
        _athensId = athens.Id;
        _patrasId = patras.Id;
    }

    private AppDbContext NewDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_dbName).Options);

    private async Task<int> AddAlert(int storeId, string productName, DateTime? resolvedAt = null, DateTime? notifiedAt = null)
    {
        using var db = NewDb();
        var alert = new LowStockAlert
        {
            Product = new Product { Name = productName, Sku = $"SKU-{Guid.NewGuid():N}", UnitPrice = 1, Supplier = new Supplier { Name = "Acme" } },
            StoreId = storeId,
            QuantityAtDetection = 1,
            ReorderLevelAtDetection = 5,
            ResolvedAt = resolvedAt,
            NotifiedAt = notifiedAt
        };
        db.LowStockAlerts.Add(alert);
        await db.SaveChangesAsync();
        return alert.Id;
    }

    private async Task<LowStockNotifyResult> Notify(EmailOptions? options = null)
    {
        using var db = NewDb();
        return await new LowStockNotifier(db, _email, Options.Create(options ?? new EmailOptions()),
            NullLogger<LowStockNotifier>.Instance).NotifyAsync();
    }

    private async Task<LowStockAlert> Alert(int id)
    {
        using var db = NewDb();
        return await db.LowStockAlerts.AsNoTracking().SingleAsync(a => a.Id == id);
    }

    private EmailMessage EmailTo(string to) => Assert.Single(_email.Sent, m => m.To == to);

    [Fact]
    public async Task Admin_gets_every_store_and_a_user_only_their_own()
    {
        await AddAlert(_athensId, "Coffee");
        await AddAlert(_patrasId, "Tea");

        await Notify();

        Assert.Equal(3, _email.Sent.Count); // one digest per recipient, not one email per alert
        var admin = EmailTo("admin@test.local");
        Assert.Contains("Coffee", admin.Html);
        Assert.Contains("Tea", admin.Html);
        Assert.Contains("2 νέες", admin.Subject);

        var athens = EmailTo("athens@test.local");
        Assert.Contains("Coffee", athens.Html);
        Assert.DoesNotContain("Tea", athens.Html);

        var patras = EmailTo("patras@test.local");
        Assert.Contains("Tea", patras.Html);
        Assert.DoesNotContain("Coffee", patras.Html);
    }

    [Fact]
    public async Task A_user_with_no_new_alert_in_their_store_gets_no_email()
    {
        await AddAlert(_athensId, "Coffee");

        await Notify();

        Assert.Equal(["admin@test.local", "athens@test.local"], _email.Sent.Select(m => m.To).Order());
    }

    [Fact]
    public async Task Sent_alerts_are_marked_and_not_sent_twice()
    {
        var id = await AddAlert(_athensId, "Coffee");

        var first = await Notify();
        var second = await Notify();

        Assert.Equal(new LowStockNotifyResult(1, 2, 0), first);
        Assert.Equal(new LowStockNotifyResult(0, 0, 0), second);
        Assert.NotNull((await Alert(id)).NotifiedAt);
    }

    [Fact]
    public async Task Resolved_and_already_notified_alerts_are_skipped()
    {
        await AddAlert(_athensId, "Resolved", resolvedAt: DateTime.UtcNow);
        await AddAlert(_athensId, "Notified", notifiedAt: DateTime.UtcNow);

        var result = await Notify();

        Assert.Equal(new LowStockNotifyResult(0, 0, 0), result);
        Assert.Empty(_email.Sent);
    }

    [Fact]
    public async Task A_failed_email_leaves_its_alerts_unnotified_so_the_next_scan_retries()
    {
        var athensAlert = await AddAlert(_athensId, "Coffee");
        var patrasAlert = await AddAlert(_patrasId, "Tea");
        _email.FailFor = "athens@test.local";

        var result = await Notify();

        Assert.Equal(new LowStockNotifyResult(1, 2, 1), result);
        Assert.Null((await Alert(athensAlert)).NotifiedAt);    // its store user did not get it
        Assert.NotNull((await Alert(patrasAlert)).NotifiedAt); // everyone who should know, knows

        _email.FailFor = null;
        _email.Sent.Clear();
        var retry = await Notify();

        Assert.Equal(new LowStockNotifyResult(1, 2, 0), retry);
        Assert.NotNull((await Alert(athensAlert)).NotifiedAt);
    }

    [Fact]
    public async Task Resend_without_an_api_key_sends_nothing_and_keeps_alerts_for_later()
    {
        var id = await AddAlert(_athensId, "Coffee");

        var disabled = await Notify(new EmailOptions { Provider = EmailProvider.Resend, ApiKey = "" });

        Assert.Equal(new LowStockNotifyResult(0, 0, 0), disabled);
        Assert.Empty(_email.Sent);
        Assert.Null((await Alert(id)).NotifiedAt);

        // Once the key is there, the same alert goes out.
        var enabled = await Notify(new EmailOptions { Provider = EmailProvider.Resend, ApiKey = "key" });

        Assert.Equal(new LowStockNotifyResult(1, 2, 0), enabled);
    }

    [Fact]
    public async Task Names_are_html_encoded()
    {
        await AddAlert(_athensId, "<script>alert(1)</script>");

        await Notify();

        var html = EmailTo("admin@test.local").Html;
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("&lt;script&gt;", html);
    }
}
