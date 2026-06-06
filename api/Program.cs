using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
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
    services.AddAutoMapper(cfg => cfg.AddMaps(AppDomain.CurrentDomain.GetAssemblies()));

    // configure strongly typed settings object
    services.Configure<DbSettings>(builder.Configuration.GetSection("DbSettings"));
    services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));
    services.Configure<RateLimitSettings>(builder.Configuration.GetSection("RateLimitSettings"));

    var rateLimitSettings = builder.Configuration.GetSection("RateLimitSettings").Get<RateLimitSettings>()
        ?? new RateLimitSettings();

    services.AddRateLimiter(options =>
    {
        options.OnRejected = async (context, cancellationToken) =>
        {
            context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.HttpContext.Response.ContentType = "application/json";
            await context.HttpContext.Response.WriteAsync(
                System.Text.Json.JsonSerializer.Serialize(new { message = "Too many requests. Please try again later." }),
                cancellationToken);
        };

        options.AddPolicy("anonymous-write", context =>
        {
            var partitionKey = context.Connection.RemoteIpAddress?.ToString() ?? "unknown-anonymous";

            return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = rateLimitSettings.AnonymousWritePermitLimit,
                Window = TimeSpan.FromSeconds(rateLimitSettings.AnonymousWriteWindowSeconds),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
        });

        options.AddPolicy("authenticated-read", context =>
        {
            var userPartition = context.User.Identity?.IsAuthenticated == true
                ? context.User.Identity?.Name
                : null;
            var partitionKey = string.IsNullOrWhiteSpace(userPartition)
                ? context.Connection.RemoteIpAddress?.ToString() ?? "unknown-authenticated"
                : userPartition;

            return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = rateLimitSettings.AuthenticatedReadPermitLimit,
                Window = TimeSpan.FromSeconds(rateLimitSettings.AuthenticatedReadWindowSeconds),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
        });

        options.AddPolicy("authenticated-write", context =>
        {
            var userPartition = context.User.Identity?.IsAuthenticated == true
                ? context.User.Identity?.Name
                : null;
            var partitionKey = string.IsNullOrWhiteSpace(userPartition)
                ? context.Connection.RemoteIpAddress?.ToString() ?? "unknown-authenticated"
                : userPartition;

            return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = rateLimitSettings.AuthenticatedWritePermitLimit,
                Window = TimeSpan.FromSeconds(rateLimitSettings.AuthenticatedWriteWindowSeconds),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
        });
    });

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
    services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders =
            ForwardedHeaders.XForwardedFor |
            ForwardedHeaders.XForwardedProto |
            ForwardedHeaders.XForwardedHost;

        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });

    // configure DI for application services
    services.AddSingleton<DataContext>();

    // Auth
    services.AddScoped<IUserRepository, UserRepository>();
    services.AddScoped<IAuthService, AuthService>();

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
    services.AddScoped<ICricsheetService, CricsheetService>();
    services.AddScoped<IMatchSetupService, MatchSetupService>();
    services.AddScoped<ILiveScoringService, LiveScoringService>();
    services.AddScoped<IAnalyticsService, AnalyticsService>();
    services.AddScoped<IMatchService, MatchService>();
}

var app = builder.Build();

// ensure database and tables exist
{
    using var scope = app.Services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<DataContext>();
    await context.Init();
}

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

    app.UseRateLimiter();

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
    app.MapControllers();
}

app.Run();
