// Extensions/AuthServiceExtensions.cs
namespace StockPilot.Api.Extensions;


using StockPilot.Api.Data;
using StockPilot.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using StockPilot.Api.Services.Import;
using StockPilot.Api.Helpers;
using StockPilot.Api.Services.LowStock;
using StockPilot.Api.Services.Auth;
using StockPilot.Api.Services.Email;
public static class AppBuilderServiceExtensions
{
    public const string CorsPolicyName = "AllowVueDev";

    public static IServiceCollection AddDatabase(
        this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"] ?? "PostgreSql";
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        services.AddDbContext<AppDbContext>(options =>
        {
            switch (provider.ToLowerInvariant())
            {
                case "postgresql":
                    options.UseNpgsql(connectionString);
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Άγνωστος database provider '{provider}'. Υποστηρίζεται: PostgreSql.");
            }
        });
        return services;
    }
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ITokenService, TokenService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = configuration["Jwt:Issuer"],
                    ValidAudience = configuration["Jwt:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!)),
                    // The default tolerance is 5 minutes, which would make our 5-minute tokens live for about 10.
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        services.AddAuthorizationBuilder()
        .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());
        return services;
    }

    public static IServiceCollection AddAppCors(
        this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        services.AddCors(options =>
            options.AddPolicy(CorsPolicyName, policy =>
                policy.WithOrigins(origins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .WithExposedHeaders("X-Total-Count")
                .SetPreflightMaxAge(TimeSpan.FromHours(1))));
        return services;
    }

    public static IServiceCollection AddProductImport(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ImportOptions>()
            .Bind(configuration.GetSection(ImportOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();



        // Both readers are registered under the same interface: the service receives them all
        // as IEnumerable<IProductImportReader> and picks one by file extension.
        services.AddSingleton<IProductImportReader, CsvProductImportReader>();
        services.AddSingleton<IProductImportReader, XlsxProductImportReader>();
        services.AddScoped<ProductImportService>();
        return services;
    }

    public static IServiceCollection AddPaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<PagingOptions>()
            .Bind(configuration.GetSection(PagingOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        return services;
    }

        public static IServiceCollection AddLowStockMonitoring(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LowStockOptions>()
            .Bind(configuration.GetSection(LowStockOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddScoped<LowStockScanner>();
        services.AddScoped<LowStockNotifier>();
        // Only registered where the setting says so (e.g. it can be switched off without a code change).
        if (configuration.GetValue("LowStock:Enabled", true))
        {
            services.AddHostedService<LowStockMonitor>();
        }
        return services;
    }
        public static IServiceCollection AddRefreshTokens(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AuthOptions>()
            .Bind(configuration.GetSection(AuthOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Scoped, not singleton: it depends on AppDbContext, which lives for one request.
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();

        services.AddOptions<RefreshTokenPurgeOptions>()
            .Bind(configuration.GetSection(RefreshTokenPurgeOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddScoped<RefreshTokenPurger>();
        // Like the low-stock monitor: the timer can be switched off without a code change.
        if (configuration.GetValue("RefreshTokenPurge:Enabled", true))
        {
            services.AddHostedService<RefreshTokenPurgeService>();
        }
        return services;
    }

    public static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The setting picks the implementation; everything else only asks for IEmailSender.
        // A missing ApiKey does NOT stop the app: EmailOptions.IsEnabled is false, so the notifier
        // sends nothing, and the log-only sender below just keeps the DI graph complete.
        var provider = configuration.GetValue("Email:Provider", EmailProvider.Log);
        var hasApiKey = !string.IsNullOrWhiteSpace(configuration["Email:ApiKey"]);
        if (provider == EmailProvider.Resend && hasApiKey)
        {
            // A "typed client": IHttpClientFactory creates the HttpClient and reuses its connections,
            // so we avoid both socket exhaustion (new HttpClient every time) and stale DNS (one forever).
            services.AddHttpClient<IEmailSender, ResendEmailSender>(client =>
            {
                client.BaseAddress = new Uri("https://api.resend.com/");
                client.Timeout = TimeSpan.FromSeconds(15);
            });
        }
        else
        {
            services.AddSingleton<IEmailSender, LogEmailSender>();
        }
        return services;
    }
    
}