using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using StockPilot.Api.Data;
using StockPilot.Api.Dtos;
using StockPilot.Api.Models;

namespace StockPilot.Api.Tests;

public class RefreshEndpointTests : IClassFixture<StockPilotApiFactory>
{
    private const string CookieName = "refresh_token";
    private const string Password = "SecurePassword123!";

    private readonly StockPilotApiFactory _factory;
    private readonly HttpClient _client;

    public RefreshEndpointTests(StockPilotApiFactory factory)
    {
        _factory = factory;
        // By default the test client stores cookies itself and applies the cookie's Path rule. Our cookie has
        // Path=/api/auth (what the browser sees behind the proxy), but the test server has no proxy and
        // serves /auth/..., so the client would never send it. We switch that off and send the Cookie header
        // by hand: each test then controls exactly which token is "in the browser".
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
    }

    private record Login(string Email, string AccessToken, string RefreshToken, HttpResponseMessage Response);

    private async Task<Login> LoginNewUser()
    {
        var email = $"refresh_{Guid.NewGuid():N}@test.com";
        var register = await _client.PostAsJsonAsync("/auth/register", new RegisterDto { Email = email, Password = Password });
        register.EnsureSuccessStatusCode();

        var response = await _client.PostAsJsonAsync("/auth/login", new LoginDto { Email = email, Password = Password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        return new Login(email, body!["token"], RefreshCookieValue(response)!, response);
    }

    private static string? SetCookieHeader(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith(CookieName + "="))
            : null;

    private static string? RefreshCookieValue(HttpResponseMessage response) =>
        SetCookieHeader(response)?.Split(';')[0][(CookieName.Length + 1)..];

    private Task<HttpResponseMessage> Post(string url, string? refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (refreshToken is not null)
            request.Headers.Add("Cookie", $"{CookieName}={refreshToken}");
        return _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> GetProtected(string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/alerts/low-stock");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return _client.SendAsync(request);
    }

    private async Task<List<RefreshToken>> RowsFor(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.RefreshTokens.AsNoTracking()
            .Where(t => t.User!.Email == email)
            .OrderBy(t => t.Id)
            .ToListAsync();
    }

    // Time travel without a fake clock: rewrite a row as if it had been used or created earlier.
    private async Task Edit(int rowId, Action<RefreshToken> change)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.RefreshTokens.SingleAsync(t => t.Id == rowId);
        change(row);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Login_sets_an_HttpOnly_strict_cookie_and_stores_only_the_hash()
    {
        var login = await LoginNewUser();

        var header = SetCookieHeader(login.Response)!;
        Assert.Contains("httponly", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", header, StringComparison.OrdinalIgnoreCase);

        var row = Assert.Single(await RowsFor(login.Email));
        Assert.NotEqual(login.RefreshToken, row.TokenHash);
    }

    [Fact]
    public async Task Login_access_token_lives_about_five_minutes()
    {
        var login = await LoginNewUser();

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(login.AccessToken);
        Assert.InRange((jwt.ValidTo - DateTime.UtcNow).TotalSeconds, 240, 300);
    }

    [Fact]
    public async Task Refresh_rotates_the_cookie_and_returns_a_working_access_token()
    {
        var login = await LoginNewUser();

        var refresh = await Post("/auth/refresh", login.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var newCookie = RefreshCookieValue(refresh);
        Assert.False(string.IsNullOrWhiteSpace(newCookie));
        Assert.NotEqual(login.RefreshToken, newCookie);

        var body = await refresh.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        var protectedResponse = await GetProtected(body!["token"]);
        Assert.Equal(HttpStatusCode.OK, protectedResponse.StatusCode);
    }

    [Fact]
    public async Task Refresh_without_a_cookie_is_unauthorized()
    {
        var response = await Post("/auth/refresh", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_with_an_unknown_token_is_unauthorized_and_clears_the_cookie()
    {
        var response = await Post("/auth/refresh", "not-a-real-token");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("1970", SetCookieHeader(response));   // an expiry in the past = delete
    }

    [Fact]
    public async Task Refresh_with_an_expired_token_is_unauthorized()
    {
        var login = await LoginNewUser();
        var row = Assert.Single(await RowsFor(login.Email));
        await Edit(row.Id, r => r.ExpiresAt = DateTime.UtcNow.AddMinutes(-1));

        var response = await Post("/auth/refresh", login.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Reusing_a_spent_token_after_the_grace_window_revokes_the_whole_session()
    {
        var login = await LoginNewUser();
        var refresh = await Post("/auth/refresh", login.RefreshToken);
        var secondToken = RefreshCookieValue(refresh)!;
        var spentRow = (await RowsFor(login.Email))[0];
        await Edit(spentRow.Id, r => r.UsedAt = DateTime.UtcNow.AddMinutes(-1));

        var reuse = await Post("/auth/refresh", login.RefreshToken);
        var legitimateChild = await Post("/auth/refresh", secondToken);

        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, legitimateChild.StatusCode);   // the whole family is dead
        Assert.All(await RowsFor(login.Email), r => Assert.NotNull(r.RevokedAt));
    }

    [Fact]
    public async Task A_second_refresh_right_after_the_first_does_not_rotate_again()
    {
        var login = await LoginNewUser();
        var first = await Post("/auth/refresh", login.RefreshToken);
        var secondToken = RefreshCookieValue(first)!;

        var second = await Post("/auth/refresh", login.RefreshToken);   // the "other tab", same old cookie

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Null(SetCookieHeader(second));                           // no new cookie: the first tab already got it
        Assert.Equal(2, (await RowsFor(login.Email)).Count);            // no third token was created
        Assert.Equal(HttpStatusCode.OK, (await Post("/auth/refresh", secondToken)).StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_session_and_clears_the_cookie()
    {
        var login = await LoginNewUser();

        var logout = await Post("/auth/logout", login.RefreshToken);   // note: no access token sent

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains("1970", SetCookieHeader(logout));
        Assert.All(await RowsFor(login.Email), r => Assert.NotNull(r.RevokedAt));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/auth/refresh", login.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Logout_without_a_cookie_is_still_no_content()
    {
        var response = await Post("/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task An_access_token_that_expired_two_minutes_ago_is_rejected()
    {
        // Built by hand with the app's own key, so only the expiry is wrong.
        var config = _factory.Services.GetRequiredService<IConfiguration>();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var jwt = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: [new Claim(JwtRegisteredClaimNames.Sub, "1")],
            notBefore: DateTime.UtcNow.AddMinutes(-10),
            expires: DateTime.UtcNow.AddMinutes(-2),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        var response = await GetProtected(new JwtSecurityTokenHandler().WriteToken(jwt));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}