using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Starter.Api.Data;
using Starter.Api.Domain;
using Starter.Api.Features.Auth;
using Starter.Api.Features.Teams;
using Starter.Api.Features.Todos;

const string FrontendCorsPolicy = "frontend";

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddHttpContextAccessor();
// The configuration picks the database: SQLite locally, SQL Server in the container (Database:Provider=SqlServer).
var databaseProvider = builder.Configuration["Database:Provider"] ?? "Sqlite";
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default saknas.");
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (databaseProvider == "SqlServer")
        options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
    else
        options.UseSqlite(connectionString);
});
// Users and roles in the database, with hashed passwords (PBKDF2) and lockout.
builder.Services
    .AddIdentityCore<AppUser>(o =>
    {
        // Length beats complexity rules (OWASP, NIST 800-63B): a long passphrase without digits is stronger
        // than "Password1!", so we only require a length.
        o.Password.RequiredLength = 12;
        o.Password.RequireDigit = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();

// Tokens: TokenIssuer signs them at login, JwtBearer checks the signature and lifetime on every request.
// The signing key is the app's most important secret. Without a real one the app refuses to start:
// a clear error on your own machine is much better than an app that runs without protection.
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .Validate(o => Encoding.UTF8.GetByteCount(o.Key ?? "") >= JwtOptions.MinimumKeyBytes,
        $"Jwt:Key saknas eller är kortare än {JwtOptions.MinimumKeyBytes} byte. Sätt den med dotnet user-secrets.")
    .ValidateOnStart();
builder.Services.AddSingleton<TokenIssuer>();
builder.Services.AddScoped<RefreshTokenService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>, TimeProvider>((o, jwtOptions, time) =>
    {
        var jwt = jwtOptions.Value;
        o.MapInboundClaims = false; // keep the names sub, role and team
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),

            // "Has the token expired?" is checked against the app's clock, the same one TokenIssuer uses.
            // The default validator reads DateTime.UtcNow directly, so tests with a fake clock could not use it.
            LifetimeValidator = (notBefore, expires, _, parameters) =>
            {
                var now = time.GetUtcNow().UtcDateTime;
                return expires is not null
                    && now < expires.Value + parameters.ClockSkew
                    && (notBefore is null || now + parameters.ClockSkew >= notBefore.Value);
            },
            NameClaimType = "sub",
            RoleClaimType = "role",
        };
    });
builder.Services.AddAuthorizationBuilder()
    // Everything requires a logged-in user unless it says otherwise. A new endpoint that someone forgets to
    // protect is closed from the start: forgetting should make it closed, never open.
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(Policies.CanDeleteTodos, policy => policy.RequireRole(Roles.TeamLead));

builder.Services.AddScoped<TeamContext>();
builder.Services.AddScoped<ITodoRepository, TodoRepository>();
builder.Services.AddScoped<TodoService>();

// The customer works in Swedish time, wherever the server runs (kravspec: "Svensk tid, alltid").
var deadlineTimeZone = TimeZoneInfo.FindSystemTimeZoneById(builder.Configuration["Deadlines:TimeZone"] ?? "Europe/Stockholm");
builder.Services.AddSingleton(sp => new DeadlineCalendar(sp.GetRequiredService<TimeProvider>(), deadlineTimeZone));

var frontendOrigin = builder.Configuration["Frontend:Origin"] ?? "http://localhost:5173";
builder.Services.AddCors(options =>
    options.AddPolicy(FrontendCorsPolicy, policy => policy
        .WithOrigins(frontendOrigin)
        .WithHeaders("Content-Type", "Authorization")
        .WithMethods("GET", "POST", "PUT", "DELETE")));

var searchPermitLimit = builder.Configuration.GetValue("RateLimiting:SearchPermitLimit", 60);
var authPermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitLimit", 5);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }

        return ValueTask.CompletedTask;
    };
    // One bucket per logged-in user, taken from the verified token. A header would let the caller pick a new
    // bucket for every request and never hit the limit.
    options.AddPolicy("search", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: httpContext.User.FindFirst("sub")?.Value ?? "anonymous",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = searchPermitLimit,
            Window = TimeSpan.FromMinutes(1),
        }));

    // Login and register: 5 attempts per minute per IP address. Identity's Lockout protects one account; this
    // protects the endpoint, also against one password tried on a thousand accounts. Per IP and not one shared
    // bucket, or an attacker could lock everyone out of the login with five bad requests a minute.
    // (Behind a proxy in production, ForwardedHeaders must be on, or every request has the proxy's address.)
    options.AddPolicy("auth", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = authPermitLimit,
            Window = TimeSpan.FromMinutes(1),
        }));
});

var app = builder.Build();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Cross-Origin-Resource-Policy"] = "same-origin";
    await next();
});

using (var scope = app.Services.CreateScope())
{
    // Good enough for a starter. A real project uses EF Core migrations instead.
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();

    // The roles are needed everywhere, also in production: registration gives new users the role Member.
    await RoleSeed.ApplyAsync(scope.ServiceProvider);

    // Local users for trying the app out. Never in production.
    if (!app.Environment.IsProduction())
    {
        await UserSeed.ApplyAsync(scope.ServiceProvider, app.Configuration, app.Logger);
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseCors(FrontendCorsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

app.Run();

/// <summary>Exposed so integration tests can start the app with WebApplicationFactory.</summary>
public partial class Program;
