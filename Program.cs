// =========================================================
// PickleHub: ASP.NET Core backend
// Starts the web server, connects to SQLite, sets up login,
// and serves the HTML pages from the wwwroot folder.
// =========================================================

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using PickleHub.Data;
using PickleHub.Endpoints;
using PickleHub.Models;

var builder = WebApplication.CreateBuilder(args);

// ---------- Database (SQLite file: picklehub.db) ----------
string connectionString = builder.Configuration.GetConnectionString("PickleHub") ?? "Data Source=picklehub.db";
builder.Services.AddDbContext<PickleHubDbContext>(options => options.UseSqlite(connectionString));

// ---------- Login with a secure cookie ----------
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "PickleHub.Auth";
        options.Cookie.HttpOnly = true;                       // JavaScript cannot read the cookie
        options.Cookie.SameSite = SameSiteMode.Strict;        // other websites cannot send it (CSRF protection)
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(2);
        options.SlidingExpiration = true;
        options.LoginPath = "/login.html";

        // For /api/... requests, answer with 401/403 instead of redirecting to the login page.
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            else
                context.Response.Redirect("/login.html");
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
            else
                context.Response.Redirect("/login.html");
            return Task.CompletedTask;
        };
    });

// ---------- Who can do what ----------
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("PlayerOnly", policy => policy.RequireRole(Roles.Player));
    options.AddPolicy("AdminOnly", policy => policy.RequireRole(Roles.Admin));
});

var app = builder.Build();

// ---------- Create the database and sample data on first run ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PickleHubDbContext>();
    SeedData.Initialize(db);
}

app.UseAuthentication();
app.UseAuthorization();

// ---------- Protect the dashboard pages on the server ----------
// Players cannot open the admin page and vice versa, even by typing the address.
app.Use(async (context, next) =>
{
    string path = context.Request.Path.Value?.ToLowerInvariant() ?? "";

    if (path == "/player-dashboard.html" && !context.User.IsInRole(Roles.Player))
    {
        context.Response.Redirect("/login.html");
        return;
    }
    if (path == "/admin-dashboard.html" && !context.User.IsInRole(Roles.Admin))
    {
        context.Response.Redirect("/login.html");
        return;
    }

    // Dashboard pages are not cached, so the Back button after Logout does not show them.
    if (path.EndsWith("dashboard.html"))
    {
        context.Response.Headers.CacheControl = "no-store";
    }

    await next();
});

// ---------- Serve the HTML, CSS and JavaScript from wwwroot ----------
app.UseDefaultFiles();   // "/" opens index.html
app.UseStaticFiles();

// ---------- API endpoints ----------
app.MapAuthEndpoints();
app.MapPlayerEndpoints();
app.MapAdminEndpoints();
app.MapProfileEndpoints();

app.Run();