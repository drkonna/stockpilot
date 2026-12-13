using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using StockPilot.Api.Data;
using StockPilot.Api.Dtos;
using StockPilot.Api.Helpers;
using StockPilot.Api.Models;
using StockPilot.Api.Services;
using StockPilot.Api.Services.Auth;
using  static StockPilot.Api.Helpers.RefreshCookieHelper;
using  static StockPilot.Api.Helpers.ValidationHelper;

using System.Diagnostics;


namespace StockPilot.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").WithTags("Auth").AllowAnonymous();
        group.MapPost("/register", async (RegisterDto dto, AppDbContext db, ILogger<Program> logger) =>
        {
            if (!TryValidate(dto, out var errors))
                return Results.ValidationProblem(errors);

            var emailTaken = await db.Users.AnyAsync(u => u.Email == dto.Email);
            if (emailTaken)
            {
                logger.LogWarning("Προσπάθεια εγγραφής με ήδη υπαρκτό email: {Email}", dto.Email);
                return Results.Conflict(new { message = "Υπάρχει ήδη χρήστης με αυτό το email." });
            }
            var centralStore = await db.Stores.FirstAsync(s => s.IsCentral);
            var user = new User
            {
                Email = dto.Email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
                StoreId = centralStore.Id,
                CreatedAt = DateTime.UtcNow
            };

            db.Users.Add(user);
            await db.SaveChangesAsync();

            logger.LogInformation("Νέος χρήστης εγγράφηκε: {Email} (Id: {UserId})", user.Email, user.Id);

            return Results.Created($"/users/{user.Id}", new { user.Id, user.Email, user.Role, user.CreatedAt });
        })
        .WithName("Register");

        group.MapPost("/login", async (
            LoginDto dto,
            AppDbContext db,
            ITokenService tokenService,
            IRefreshTokenService refreshTokens,
            IOptions<AuthOptions> authOptions,
            HttpResponse response,
            ILogger<Program> logger) =>
        {
            if (!TryValidate(dto, out var errors))
                return Results.ValidationProblem(errors);

            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == dto.Email);
            if (user is null || !BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
            {
                logger.LogWarning("Αποτυχημένη προσπάθεια login για {Email}", dto.Email);
                return Results.Unauthorized();

            }

            logger.LogInformation("Επιτυχές login για {Email}", user.Email);

            // Short-lived access token in the body, long-lived refresh token only in the HttpOnly cookie.
            var refresh = await refreshTokens.IssueAsync(user);
            RefreshCookieHelper.Set(response, authOptions.Value, refresh);
            return Results.Ok(new { token = tokenService.GenerateToken(user) });
        })
            .WithName("Login");

        group.MapPost("/refresh", async (
            HttpRequest request,
            HttpResponse response,
            ITokenService tokenService,
            IRefreshTokenService refreshTokens,
            IOptions<AuthOptions> authOptions) =>
        {
            var options = authOptions.Value;
            var rawToken = request.Cookies[options.RefreshCookieName];
            if (string.IsNullOrEmpty(rawToken))
                return Results.Unauthorized();

            var result = await refreshTokens.RotateAsync(rawToken);
            if (result.Status == RefreshStatus.Invalid)
            {
                // Drop the dead cookie so the browser stops sending it.
                RefreshCookieHelper.Clear(response, options);
                return Results.Unauthorized();
            }

            // Rotated: hand over the new refresh token.
            // GraceReplay: the other tab already received it, and the browser's cookie jar is shared.
            if (result.NewToken is not null)
                RefreshCookieHelper.Set(response, options, result.NewToken);

            return Results.Ok(new { token = tokenService.GenerateToken(result.User!) });
        })
            .WithName("Refresh");

        group.MapPost("/logout", async (
            HttpRequest request,
            HttpResponse response,
            IRefreshTokenService refreshTokens,
            IOptions<AuthOptions> authOptions) =>
        {
            var options = authOptions.Value;
            var rawToken = request.Cookies[options.RefreshCookieName];
            if (!string.IsNullOrEmpty(rawToken))
                await refreshTokens.RevokeAsync(rawToken);

            RefreshCookieHelper.Clear(response, options);
            return Results.NoContent();
        })
            .WithName("Logout");

        return app;
    }
}