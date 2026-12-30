using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using WebApi.Helpers;
using WebApi.Repositories;
using WebApi.Services;

const string FrontendCorsPolicy = "FrontendOrigins";

static string RequireSetting(string? value, string key)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        throw new InvalidOperationException($"{key} configuration is missing. Supply it via configuration or environment variables.");
    }

    return value;
}

static string[] RequireAllowedOrigins(string[]? origins)
{
    var normalizedOrigins = origins?
        .Where(origin => !string.IsNullOrWhiteSpace(origin))
        .Select(origin => origin.TrimEnd('/'))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray() ?? [];

    if (normalizedOrigins.Length == 0)
    {
        throw new InvalidOperationException("Cors:AllowedOrigins configuration is missing. Supply at least one frontend origin via configuration or environment variables.");
    }

    return normalizedOrigins;
}

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 65536; // 64 KB global default
});

// add services to DI container
{
    var services = builder.Services;
    var env = builder.Environment;
  
    var allowedOrigins = RequireAllowedOrigins(
        builder.Configuration.GetSection("Cors").Get<CorsSettings>()?.AllowedOrigins);

    services.AddCors(options =>
    {
        options.AddPolicy(FrontendCorsPolicy, policy =>
        {
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyMethod()
                .AllowAnyHeader();
        });
    });
    services.AddControllers().AddJsonOptions(x =>
    {
        // serialize enums as strings in api responses (e.g. Role)
        x.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());

        // ignore omitted parameters on models to enable optional params (e.g. Team update)
        x.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

    // configure strongly typed settings object
    services.Configure<DbSettings>(builder.Configuration.GetSection("DbSettings"));
    services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));
    services.Configure<AccountSettings>(builder.Configuration.GetSection("Accounts"));
    services.Configure<RateLimitSettings>(builder.Configuration.GetSection("RateLimitSettings"));

    services.AddRequestRateLimits(builder.Configuration);
    services.AddTrustedProxies(builder.Configuration);

    var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>()
        ?? throw new InvalidOperationException("JwtSettings configuration is missing.");
    var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
        RequireSetting(jwtSettings.Secret, "JwtSettings:Secret")));

    services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true,
                ValidIssuer = jwtSettings.Issuer,
                ValidAudience = jwtSettings.Audience,
                IssuerSigningKey = signingKey,
                ClockSkew = TimeSpan.Zero
            };
        });

    services.AddAuthorization();

    // configure DI for application services
    services.AddSingleton<DataContext>();
    services.AddSingleton<AccountSetup>();
    services.AddSingleton<PlayerStatsCache>();

    // Auth
    services.AddScoped<IUserRepository, UserRepository>();
    services.AddScoped<IAuthService, AuthService>();
    services.AddSingleton<FailedLoginLimiter>();

    // Club
    services.AddScoped<IClubRepository, ClubRepository>();
    services.AddScoped<IClubService, ClubService>();

    // Team
    services.AddScoped<ITeamRepository, TeamRepository>();
    services.AddScoped<ITeamService, TeamService>();
    services.AddScoped<IPlayerRepository, PlayerRepository>();
    services.AddScoped<IPlayerService, PlayerService>();
    services.AddScoped<IMatchRepository, MatchRepository>();
    services.AddScoped<IMatchStatusService, MatchStatusService>();
    services.AddScoped<ILiveContextLoader, LiveContextLoader>();
    services.AddScoped<ICricsheetImportService, CricsheetImportService>();
    services.AddScoped<ICricsheetExportService, CricsheetExportService>();
    services.AddScoped<IMatchSetupService, MatchSetupService>();
    services.AddScoped<ILiveScoringService, LiveScoringService>();
    services.AddScoped<IAnalyticsService, AnalyticsService>();
    services.AddScoped<IMatchService, MatchService>();
}

var app = builder.Build();

await app.Services.GetRequiredService<AccountSetup>().Run();

// configure HTTP request pipeline
{
    app.UseForwardedHeaders();

    if (!app.Environment.IsDevelopment())
    {
        app.UseHsts();
    }

    app.UseMiddleware<SecurityHeadersMiddleware>();

    // global cors policy
    app.UseCors(FrontendCorsPolicy);

    // global error handler
    app.UseMiddleware<ErrorHandlerMiddleware>();

    app.UseAuthenticationWithRateLimits();

    app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
    app.MapControllers();
}

app.Run();
