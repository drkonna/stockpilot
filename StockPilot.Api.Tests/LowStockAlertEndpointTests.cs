using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockPilot.Api.Data;
using StockPilot.Api.Models;

namespace StockPilot.Api.Tests;

public class LowStockAlertEndpointTests : IClassFixture<StockPilotApiFactory>
{
    private readonly StockPilotApiFactory _factory;

    public LowStockAlertEndpointTests(StockPilotApiFactory factory) => _factory = factory;

    private record Seeded(int CentralId, int BranchId, string OpenSku, string ResolvedSku);

    // The database is shared by all tests of this class, so every test creates its own products and its own
    // branch store, and asserts only about those rows.
    private async Task<Seeded> Seed()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var central = await db.Stores.FirstAsync(s => s.IsCentral);
        var branch = new Store { Name = $"Branch {Guid.NewGuid():N}", Code = Guid.NewGuid().ToString("N")[..8] };
        var supplier = new Supplier { Name = "Acme" };
        var openSku = $"AL-{Guid.NewGuid():N}";
        var resolvedSku = $"AL-{Guid.NewGuid():N}";
        var open = new Product { Name = "Open alert", Sku = openSku, UnitPrice = 10, Supplier = supplier };
        var resolved = new Product { Name = "Resolved alert", Sku = resolvedSku, UnitPrice = 10, Supplier = supplier };
        db.Stores.Add(branch);
        db.Products.AddRange(open, resolved);
        await db.SaveChangesAsync();

        db.LowStockAlerts.AddRange(
            new LowStockAlert { ProductId = open.Id, StoreId = central.Id, QuantityAtDetection = 1, ReorderLevelAtDetection = 5, CreatedAt = DateTime.UtcNow.AddHours(-2) },
            new LowStockAlert { ProductId = open.Id, StoreId = branch.Id, QuantityAtDetection = 2, ReorderLevelAtDetection = 5, CreatedAt = DateTime.UtcNow.AddHours(-1) },
            new LowStockAlert { ProductId = resolved.Id, StoreId = central.Id, QuantityAtDetection = 0, ReorderLevelAtDetection = 5, ResolvedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        return new Seeded(central.Id, branch.Id, openSku, resolvedSku);
    }

    private async Task<HttpClient> ClientFor(string role, int? storeId = null)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await TestAuth.LoginAs(_factory, role, storeId));
        return client;
    }

    private static string Sku(JsonElement row) => row.GetProperty("sku").GetString()!;
    private static int StoreId(JsonElement row) => row.GetProperty("storeId").GetInt32();

    [Fact]
    public async Task Admin_sees_open_alerts_of_every_store_but_not_resolved_ones()
    {
        var s = await Seed();
        var admin = await ClientFor("Admin");

        var rows = await admin.GetFromJsonAsync<JsonElement[]>("/alerts/low-stock");

        Assert.Contains(rows!, r => Sku(r) == s.OpenSku && StoreId(r) == s.CentralId);
        Assert.Contains(rows!, r => Sku(r) == s.OpenSku && StoreId(r) == s.BranchId);
        Assert.DoesNotContain(rows!, r => Sku(r) == s.ResolvedSku);
    }

    [Fact]
    public async Task Regular_user_sees_only_their_own_store_even_when_asking_for_another()
    {
        var s = await Seed();
        var branchUser = await ClientFor("User", s.BranchId);

        // The user asks for the central store, but the server scopes the answer to their own store.
        var rows = await branchUser.GetFromJsonAsync<JsonElement[]>($"/alerts/low-stock?storeId={s.CentralId}");

        Assert.All(rows!, r => Assert.Equal(s.BranchId, StoreId(r)));
        Assert.Contains(rows!, r => Sku(r) == s.OpenSku);
    }

    [Fact]
    public async Task Alerts_are_returned_newest_first()
    {
        var s = await Seed();
        var admin = await ClientFor("Admin");

        var rows = await admin.GetFromJsonAsync<JsonElement[]>("/alerts/low-stock");

        var mine = rows!.Where(r => Sku(r) == s.OpenSku).Select(StoreId).ToArray();
        Assert.Equal(new[] { s.BranchId, s.CentralId }, mine);   // branch alert is 1 h old, central is 2 h old
    }

    [Fact]
    public async Task Anonymous_request_is_rejected()
    {
        var response = await _factory.CreateClient().GetAsync("/alerts/low-stock");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}