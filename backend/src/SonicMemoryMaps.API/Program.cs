
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

using SonicMemoryMaps.Infrastructure.Persistence;
using SonicMemoryMaps.API.Services;
using SonicMemoryMaps.Application.Abstractions;
using SonicMemoryMaps.Application.Profiles;
using SonicMemoryMaps.Infrastructure.Persistence.Repositories;
using SonicMemoryMaps.Application.Memories;
using SonicMemoryMaps.Infrastructure.Storage;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// --------------------------------------------------
// Configuration
// --------------------------------------------------

var supabaseUrl = builder.Configuration["Supabase:Url"];
var supabaseAudience = builder.Configuration["Supabase:Jwt:Audience"];

if (!Uri.TryCreate(supabaseUrl, UriKind.Absolute, out var supabaseUri) ||
    supabaseUri.Scheme != Uri.UriSchemeHttps)
{
    throw new InvalidOperationException(
        "A valid HTTPS Supabase URL must be configured.");
}

if (string.IsNullOrWhiteSpace(supabaseAudience))
{
    throw new InvalidOperationException(
        "Supabase JWT audience is not configured.");
}

var supabaseAuthority =
    $"{supabaseUri.GetLeftPart(UriPartial.Authority)}/auth/v1";

// --------------------------------------------------
// Database
// --------------------------------------------------

var connectionString =
    builder.Configuration.GetConnectionString("SonicMemoryMaps");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string is not configured.");
}

builder.Services.AddDbContext<SonicMemoryMapsDbContext>(options =>
{
    options.UseNpgsql(
        connectionString,
        npgsql => npgsql.UseNetTopologySuite());
});

// --------------------------------------------------
// CORS
// --------------------------------------------------

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

if (allowedOrigins.Length == 0 &&
    builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException(
        "At least one CORS origin must be configured in Development.");
}

if (allowedOrigins.Any(origin =>
    !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
    (uri.Scheme != Uri.UriSchemeHttps &&
     !(builder.Environment.IsDevelopment() &&
       uri.Scheme == Uri.UriSchemeHttp)) ||
    !string.IsNullOrEmpty(uri.UserInfo) ||
    uri.AbsolutePath != "/" ||
    !string.IsNullOrEmpty(uri.Query) ||
    !string.IsNullOrEmpty(uri.Fragment)))
{
    throw new InvalidOperationException(
        "CORS origins must be valid HTTPS origins. HTTP is permitted only in Development.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("ProductionCors", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins);
        }

        policy
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// --------------------------------------------------
// Authentication - Supabase JWT
// --------------------------------------------------

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = supabaseAuthority;
        options.Audience = supabaseAudience;
        options.RequireHttpsMetadata = true;

        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = supabaseAuthority,

                ValidateAudience = true,
                ValidAudience = supabaseAudience,

                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidAlgorithms =
                [
                    SecurityAlgorithms.EcdsaSha256
                ],

                NameClaimType = "sub",
                RoleClaimType = "role",

                ClockSkew = TimeSpan.FromMinutes(1)
            };
    });

// --------------------------------------------------
// Authorization
// --------------------------------------------------

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy =
        new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build();
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("audio-upload-authorization", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.FindFirst("sub")?.Value
                ?? "unknown-user",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// --------------------------------------------------
// API Services
// --------------------------------------------------

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer",
        new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter your Supabase access token."
        });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(
                "Bearer", document)] = []
        });
});

// --------------------------------------------------
// Health Checks
// --------------------------------------------------

builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<SonicMemoryMapsDbContext>(
        name: "database");

// --------------------------------------------------
// Problem Details
// --------------------------------------------------

builder.Services.AddProblemDetails();

// --------------------------------------------------
// Dependency Injection
// --------------------------------------------------

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<ICurrentUser, CurrentUser>();

builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<IProfileRepository, ProfileRepository>();

builder.Services.AddScoped<IMemoryRepository, MemoryRepository>();
builder.Services.AddScoped<IMemoryAccessRepository, MemoryAccessRepository>();

builder.Services.AddScoped<IMemoryService, MemoryService>();

builder.Services.AddScoped<IAudioUploadService, AudioUploadService>();
builder.Services.AddScoped<IMemoryPlaybackService, MemoryPlaybackService>();

builder.Services.AddHttpClient<
    IAudioStorageService,
    SupabaseAudioStorageService>();

// --------------------------------------------------
// Supabase Options
// --------------------------------------------------

builder.Services
    .AddOptions<SupabaseOptions>()
    .Bind(builder.Configuration.GetSection(
        SupabaseOptions.SectionName))
    .Validate(
        options => Uri.TryCreate(
            options.Url,
            UriKind.Absolute,
            out var uri
        ) && uri.Scheme == Uri.UriSchemeHttps,
        "Supabase URL must be a valid absolute HTTPS URL.")
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.SecretKey),
        "Supabase secret key is required.")
    .ValidateOnStart();

// --------------------------------------------------
// Supabase Storage Options
// --------------------------------------------------

builder.Services
    .AddOptions<SupabaseStorageOptions>()
    .Bind(builder.Configuration.GetSection(
        SupabaseStorageOptions.SectionName))
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.Bucket),
        "Supabase storage bucket is required.")
    .ValidateOnStart();

// --------------------------------------------------
// Build Application
// --------------------------------------------------

var app = builder.Build();

// --------------------------------------------------
// Exception Handling
// --------------------------------------------------

app.UseExceptionHandler();

// --------------------------------------------------
// Swagger - Development Only
// --------------------------------------------------

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// --------------------------------------------------
// HSTS - Production
// Render terminates TLS and enforces HTTPS at its edge.
// The backend receives HTTP from the internal proxy.
// --------------------------------------------------

if (!app.Environment.IsDevelopment())
{
    app.Use((context, next) =>
    {
        context.Request.Scheme = "https";
        return next(context);
    });

    app.UseHsts();
}

// --------------------------------------------------
// CORS
// --------------------------------------------------

app.UseCors("ProductionCors");

// --------------------------------------------------
// Authentication & Authorization
// --------------------------------------------------

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// --------------------------------------------------
// Controllers
// --------------------------------------------------

app.MapControllers();


// --------------------------------------------------
// Health Endpoints
// --------------------------------------------------

// Liveness:
// Confirms that the API process is running.
// Does not depend on database availability.

app.MapHealthChecks(
    "/health",
    new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = _ => false
    })
    .AllowAnonymous();

// Additional explicit liveness endpoint.

app.MapHealthChecks(
    "/health/live",
    new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = _ => false
    })
    .AllowAnonymous();

// Readiness:
// Checks whether required dependencies are available.

app.MapHealthChecks("/health/ready")
    .AllowAnonymous();

// Legacy database health endpoint:
// Preserves the original route and authorization behavior.

app.MapGet("/health/database", async (
    SonicMemoryMapsDbContext db) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync();

        if (!canConnect)
        {
            return Results.Problem(
                title: "Database unavailable",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Results.Ok(new
        {
            status = "Healthy",
            database = "Connected"
        });
    }
    catch
    {
        return Results.Problem(
            title: "Database unavailable",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
})
.RequireAuthorization();

// --------------------------------------------------
// Current User Endpoint
// --------------------------------------------------

app.MapGet("/auth/me", (ICurrentUser currentUser) =>
{
    return Results.Ok(new
    {
        UserId = currentUser.UserId,
        Email = currentUser.Email,
        IsAuthenticated = true
    });
})
.RequireAuthorization();


// --------------------------------------------------
// Run
// --------------------------------------------------

app.Run();

// Required for integration testing with WebApplicationFactory.
public partial class Program;
