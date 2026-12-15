using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Zentra.Web.Data;
using Zentra.Web.Models;
using Zentra.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ========================================
// Database Configuration
// ========================================

var connection = builder.Configuration
    .GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connection))
{
    throw new InvalidOperationException(
        "Configure ConnectionStrings:DefaultConnection using user secrets or environment variables. See README.md."
    );
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySQL(connection));

// ========================================
// MVC and Anti-Forgery Configuration
// ========================================

builder.Services
    .AddControllersWithViews(options =>
    {
        options.Filters.Add(
            new AutoValidateAntiforgeryTokenAttribute()
        );
    })
    .AddCookieTempDataProvider(options =>
    {
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
    });

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
});

// ========================================
// Application Services
// ========================================

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<PortalAccess>();
builder.Services.AddScoped<WriteGate>();
builder.Services.AddScoped<RequestService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<LeaveBalanceProvisioner>();
builder.Services.AddSingleton<AnnualLeaveInitializer>();
builder.Services.AddScoped<AccountService>();

builder.Services.AddSingleton<
    IPasswordHasher<User>,
    PasswordHasher<User>
>();

builder.Services.AddHttpClient();
builder.Services.AddHttpClient<IWorkforceInsightsService, WorkforceInsightsService>();

// ========================================
// Login Rate Limiting
// ========================================

// Complements the database-backed account lockout.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;

    options.AddPolicy("login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",

            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(5),
                QueueLimit = 0
            }
        ));
});

// ========================================
// Cookie Authentication
// ========================================

builder.Services
    .AddAuthentication(
        CookieAuthenticationDefaults.AuthenticationScheme
    )
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Denied";

        // Session cookie configuration.
        options.Cookie.Name = "Zentra.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;

        // Session expiration.
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;

        // Validate the authenticated user's current account.
        options.Events.OnValidatePrincipal = async context =>
        {
            var db = context.HttpContext.RequestServices
                .GetRequiredService<ApplicationDbContext>();

            var principal = context.Principal!;

            if (!int.TryParse(
                    principal.FindFirstValue(
                        ClaimTypes.NameIdentifier
                    ),
                    out var id))
            {
                context.RejectPrincipal();
                return;
            }

            var user = await db.Users
                .AsNoTracking()
                .Include(u => u.Employee)
                .SingleOrDefaultAsync(u => u.UserId == id);

            // Reject invalid, inactive, or modified accounts.
            if (user is null ||
                !user.IsActive ||
                user.SecurityStamp != principal.FindFirstValue("stamp") ||
                user.Role != principal.FindFirstValue(ClaimTypes.Role) ||
                (user.Role == Roles.Employee &&
                 user.Employee?.EmploymentStatus != "Active"))
            {
                context.RejectPrincipal();

                await context.HttpContext.SignOutAsync();
            }
        };
    });

// ========================================
// Authorization
// ========================================

// Require authentication unless explicitly marked AllowAnonymous.
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

// ========================================
// Build Application
// ========================================

var app = builder.Build();

// ========================================
// Environment and Error Handling
// ========================================

// Handle unexpected errors without re-running authentication or database queries.
// The exception middleware records the original failure in server logs.
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    context.Response.Headers["Cache-Control"] = "no-store";

    const string message = "The operation could not be confirmed. Check the record before retrying. If the problem persists, contact your administrator.";

    if (context.Request.Headers["X-Requested-With"] == "fetch" ||
        context.Request.Headers.Accept.Any(value => value?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true))
    {
        await context.Response.WriteAsJsonAsync(new { ok = false, message });
        return;
    }

    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.WriteAsync($"""
        <!doctype html>
        <html lang="en">
        <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Zentra - Service unavailable</title>
            <link rel="stylesheet" href="/css/site.css">
        </head>
        <body>
            <main class="public-content">
                <section class="surface empty-state error-page" role="alert">
                    <h1>Unable to complete the request</h1>
                    <p>{message}</p>
                    <a href="/">Return to workspace</a>
                </section>
            </main>
        </body>
        </html>
        """);
}));

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// ========================================
// HTTPS and Static Files
// ========================================

app.UseHttpsRedirection();

app.UseStaticFiles();

// ========================================
// HTTP Status Code Pages
// ========================================

app.UseStatusCodePages(async context =>
{
    var response = context.HttpContext.Response;

    var message = response.StatusCode switch
    {
        400 => "The request was invalid or its security token expired. Reload and try again.",

        403 => "You do not have permission to access this record.",

        404 => "The requested page was not found.",

        429 => "Too many sign-in attempts. Try again later.",

        _ => "The request could not be completed."
    };

    response.ContentType = "text/html; charset=utf-8";

    await response.WriteAsync($"""
        <!doctype html>
        <html lang="en">

        <head>
            <meta name="viewport"
                  content="width=device-width, initial-scale=1">

            <title>Zentra</title>

            <link rel="stylesheet" href="/css/site.css">
        </head>

        <body>

            <main class="public-content">

                <section class="surface empty-state error-page">

                    <h1>{response.StatusCode}</h1>

                    <p>{message}</p>

                    <a href="/">Return to workspace</a>

                </section>

            </main>

        </body>

        </html>
        """);
});

// ========================================
// Request Middleware
// ========================================

app.UseRouting();

app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

// ========================================
// Security and Password Change Enforcement
// ========================================

app.Use(async (context, next) =>
{
    // Prevent caching of protected application pages.
    context.Response.Headers["Cache-Control"] = "no-cache, no-store";
    context.Response.Headers["Pragma"] = "no-cache";

    if (context.User.Identity?.IsAuthenticated == true)
    {
        var path = context.Request.Path;

        bool mustChangePassword =
            context.User.FindFirstValue("must_change") == "true";

        bool allowedPath =
            path.StartsWithSegments("/Account/ChangePassword") ||
            path.StartsWithSegments("/Account/Logout") ||
            path.StartsWithSegments("/Home/Error");

        // Require users to replace their temporary password.
        if (mustChangePassword && !allowedPath)
        {
            context.Response.Redirect("/Account/ChangePassword");
            return;
        }
    }

    // Provision annual entitlements before an authenticated user opens the portal.
    // Password-change and logout requests do not need balance initialization.
    if (context.User.Identity?.IsAuthenticated == true &&
        context.User.FindFirstValue("must_change") != "true" &&
        !context.Request.Path.StartsWithSegments("/Account/Logout") &&
        !context.Request.Path.StartsWithSegments("/Home/Error"))
    {
        await context.RequestServices.GetRequiredService<AnnualLeaveInitializer>()
            .EnsureCurrentYearAsync(context.RequestAborted);
    }

    // Additional HTTP security headers.
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "same-origin";

    await next();
});

// ========================================
// Application Routing
// ========================================

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

// ========================================
// Start Application
// ========================================

app.Run();

// Allows access to Program for integration testing.
public partial class Program
{
}