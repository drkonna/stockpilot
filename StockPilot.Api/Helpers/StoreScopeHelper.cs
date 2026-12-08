using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using StockPilot.Api.Data;

namespace StockPilot.Api.Helpers;

// What the current user may see: an Admin sees every store (optionally narrowed by the client's ?storeId),
// everybody else sees ONLY their own store, whatever the client sends.
public readonly record struct StoreScope(bool IsUnauthorized, bool HasNoStore, int? StoreId);

public static class StoreScopeHelper
{
    public static async Task<StoreScope> ResolveAsync(ClaimsPrincipal user, AppDbContext db, int? requestedStoreId)
    {
        if (user.IsInRole("Admin"))
            return new StoreScope(false, false, requestedStoreId);

        var idClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (!int.TryParse(idClaim, out var userId))
            return new StoreScope(true, false, null);

        var storeId = await db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.StoreId)
            .FirstOrDefaultAsync();

        return new StoreScope(false, storeId is null, storeId);
    }
}