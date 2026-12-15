using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StockPilot.Api.Data;
using StockPilot.Api.Services.Email;

namespace StockPilot.Api.Services.LowStock;

public record LowStockNotifyResult(int AlertsNotified, int EmailsSent, int EmailsFailed);

// Emails one digest per recipient about the open alerts nobody has been told about yet (NotifiedAt == null).
// Recipients follow the same rule as StoreScopeHelper: an Admin hears about every store,
// any other user only about their own store.
//
// Retry rule: an alert gets NotifiedAt only when EVERY email that contained it was sent.
// If one recipient fails, the next scan sends the digest again, and the recipients that
// already got it receive it twice. For a project this size that is simpler than tracking
// "who got what" per recipient.
public class LowStockNotifier(
    AppDbContext db,
    IEmailSender emailSender,
    IOptions<EmailOptions> emailOptions,
    ILogger<LowStockNotifier> logger)
{
    private record PendingAlert(int Id, int StoreId, string StoreName, string ProductName, string Sku,
        int Quantity, int ReorderLevel);

    public async Task<LowStockNotifyResult> NotifyAsync(CancellationToken ct = default)
    {
        // Email is off (e.g. Resend without an API key): touch nothing, so NotifiedAt stays null
        // and these alerts are still emailed once the key is set.
        if (!emailOptions.Value.IsEnabled)
            return new LowStockNotifyResult(0, 0, 0);

        var pending = await db.LowStockAlerts
            .AsNoTracking()
            .Where(a => a.ResolvedAt == null && a.NotifiedAt == null)
            .OrderBy(a => a.Store!.Name).ThenBy(a => a.Product!.Name)
            .Select(a => new PendingAlert(a.Id, a.StoreId, a.Store!.Name, a.Product!.Name, a.Product.Sku,
                a.QuantityAtDetection, a.ReorderLevelAtDetection))
            .ToListAsync(ct);

        if (pending.Count == 0)
            return new LowStockNotifyResult(0, 0, 0);

        var storeIds = pending.Select(p => p.StoreId).Distinct().ToList();
        var recipients = await db.Users
            .AsNoTracking()
            .Where(u => u.Role == "Admin" || (u.StoreId != null && storeIds.Contains(u.StoreId.Value)))
            .Select(u => new { u.Email, IsAdmin = u.Role == "Admin", u.StoreId })
            .ToListAsync(ct);

        var sentIds = new HashSet<int>();
        var failedIds = new HashSet<int>();
        int sent = 0, failed = 0;

        foreach (var recipient in recipients)
        {
            var theirs = recipient.IsAdmin ? pending : pending.Where(p => p.StoreId == recipient.StoreId).ToList();
            if (theirs.Count == 0)
                continue;

            try
            {
                await emailSender.SendAsync(BuildDigest(recipient.Email, theirs), ct);
                sent++;
                sentIds.UnionWith(theirs.Select(p => p.Id));
            }
            // A timeout also throws an OperationCanceledException, so we only let it through on real shutdown.
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                failed++;
                failedIds.UnionWith(theirs.Select(p => p.Id));
                logger.LogWarning(ex, "Low-stock email to {To} failed; it will be retried on the next scan.",
                    recipient.Email);
            }
        }

        // An alert with no recipient at all stays un-notified: if someone is assigned to that store later,
        // they still hear about it.
        sentIds.ExceptWith(failedIds);
        if (sentIds.Count > 0)
        {
            var now = DateTime.UtcNow;
            var alerts = await db.LowStockAlerts.Where(a => sentIds.Contains(a.Id)).ToListAsync(ct);
            foreach (var alert in alerts)
            {
                alert.NotifiedAt = now;
            }
            await db.SaveChangesAsync(ct);
        }

        return new LowStockNotifyResult(sentIds.Count, sent, failed);
    }

    private static EmailMessage BuildDigest(string to, IReadOnlyList<PendingAlert> alerts)
    {
        var subject = alerts.Count == 1
            ? "StockPilot: 1 νέα ειδοποίηση χαμηλού αποθέματος"
            : $"StockPilot: {alerts.Count} νέες ειδοποιήσεις χαμηλού αποθέματος";

        // Product and store names are user input: encode them, or a name like "<script>" becomes HTML.
        static string E(string s) => WebUtility.HtmlEncode(s);

        var html = new StringBuilder();
        html.Append("<p>Τα παρακάτω προϊόντα έπεσαν στο όριο αναπαραγγελίας ή κάτω από αυτό:</p>");
        html.Append("<table border=\"1\" cellpadding=\"6\" cellspacing=\"0\">");
        html.Append("<tr><th>Κατάστημα</th><th>Προϊόν</th><th>SKU</th><th>Ποσότητα</th><th>Όριο</th></tr>");
        foreach (var a in alerts)
        {
            html.Append($"<tr><td>{E(a.StoreName)}</td><td>{E(a.ProductName)}</td><td>{E(a.Sku)}</td>")
                .Append($"<td>{a.Quantity}</td><td>{a.ReorderLevel}</td></tr>");
        }
        html.Append("</table>");

        return new EmailMessage(to, subject, html.ToString());
    }
}
