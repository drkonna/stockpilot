using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using StockPilot.Api.Data;
using StockPilot.Api.Dtos;
using StockPilot.Api.Helpers;

namespace StockPilot.Api.Endpoints;

public static class AlertEndpoints
{
    public static IEndpointRouteBuilder MapAlertEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/alerts").RequireAuthorization();

        group.MapGet("/low-stock", async (AppDbContext db, ClaimsPrincipal user, int? storeId) =>
        {
            var scope = await StoreScopeHelper.ResolveAsync(user, db, storeId);
            if (scope.IsUnauthorized) return Results.Unauthorized();
            if (scope.HasNoStore) return Results.Ok(Array.Empty<LowStockAlertDto>());

            // Open alerts only: ResolvedAt is null while the product is still low.
            var query = db.LowStockAlerts.AsNoTracking().Where(a => a.ResolvedAt == null);

            if (scope.StoreId is int scopedStoreId)
                query = query.Where(a => a.StoreId == scopedStoreId);

            var items = await query
                .OrderByDescending(a => a.CreatedAt)   // newest first
                .ThenBy(a => a.Id)
                .Select(a => new LowStockAlertDto
                {
                    Id = a.Id,
                    ProductId = a.ProductId,
                    ProductName = a.Product!.Name,
                    Sku = a.Product.Sku,
                    StoreId = a.StoreId,
                    StoreName = a.Store!.Name,
                    StoreCode = a.Store.Code,
                    QuantityAtDetection = a.QuantityAtDetection,
                    ReorderLevelAtDetection = a.ReorderLevelAtDetection,
                    CreatedAt = a.CreatedAt
                })
                .ToListAsync();

            return Results.Ok(items);
        })
            .WithName("GetLowStockAlerts");

        return app;
    }
}