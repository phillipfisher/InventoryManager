using InventoryManager.Components;
using InventoryManager.Data;
using InventoryManager.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

// "user ..." runs the account-management command instead of the web server (see UserCli).
var cliMode = UserCli.IsCliInvocation(args);
var builder = WebApplication.CreateBuilder(cliMode ? [] : args);
if (cliMode)
{
    // Keep the console clean for the command's own output.
    builder.Logging.ClearProviders();
}

// Money/date formatting is US style; times display in the configured zone (IANA id).
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
if (TimeZoneInfo.TryFindSystemTimeZoneById(builder.Configuration["TimeZone"] ?? "America/New_York", out var tz))
    Fmt.Zone = tz;

// ---- Data directory ---------------------------------------------------------
// Everything persistent (SQLite db, data-protection keys) lives under DataDirectory.
// In the container this is /data (mapped to a host folder); locally it defaults to ./App_Data.
var dataDir = builder.Configuration["DataDirectory"];
if (string.IsNullOrWhiteSpace(dataDir))
    dataDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
dataDir = Path.GetFullPath(dataDir);
Directory.CreateDirectory(dataDir);

var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = Path.Combine(dataDir, "inventory.db"),
    Cache = SqliteCacheMode.Shared,
}.ToString();

// Scoped factory so each context can see the signed-in user (for CreatedBy/UpdatedBy audit fields).
builder.Services.AddDbContextFactory<InventoryDbContext>(o => o.UseSqlite(connectionString), ServiceLifetime.Scoped);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<UserService>();

var photoDir = Path.Combine(dataDir, "photos");
Directory.CreateDirectory(photoDir);
builder.Services.AddSingleton(new PhotoStore(photoDir));
builder.Services.AddSingleton<InventoryNotifier>();
builder.Services.AddScoped<InventoryService>();

// Persist data-protection keys so antiforgery tokens / circuits survive container restarts.
builder.Services.AddDataProtection()
    .SetApplicationName("InventoryManager")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDir, "keys")));

// Running behind a reverse proxy (TLS terminated upstream) for inventory.sournerd.com.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// ---- Authentication: username/password, cookie that lasts 30 days (sliding). Every page requires sign-in.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/login";
        o.AccessDeniedPath = "/login";
        o.Cookie.Name = "inventory.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromDays(30);
        o.SlidingExpiration = true;
        o.Events.OnValidatePrincipal = async ctx =>
        {
            var users = ctx.HttpContext.RequestServices.GetRequiredService<UserService>();
            if (ctx.Principal is null || !await users.IsPrincipalValidAsync(ctx.Principal))
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddHealthChecks();

var app = builder.Build();

// Apply any pending EF Core migrations on startup.
using (var scope = app.Services.CreateScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<InventoryDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.MigrateAsync();
    // WAL gives better concurrency for a web app; the setting is persisted in the db file.
    await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
    if (app.Environment.IsDevelopment() && !cliMode) await DevSeed.RunAsync(db, scope.ServiceProvider.GetRequiredService<UserService>());
    if (!cliMode) await DefaultData.EnsureFilamentTypesAsync(db);
}

if (cliMode)
    return await UserCli.RunAsync(app.Services, args[1..]);

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// TLS is terminated at the reverse proxy in production; only redirect when not containerized.
if (!app.Configuration.GetValue<bool>("DOTNET_RUNNING_IN_CONTAINER"))
    app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// CSS, JS, icons, manifest and service worker must load on the sign-in page.
app.MapStaticAssets().AllowAnonymous();
app.MapHealthChecks("/healthz").AllowAnonymous();

// Product photos live in the data volume and are only served to signed-in users.
app.MapGet("/photos/{name}", (string name, PhotoStore photos, HttpContext ctx) =>
{
    var path = Path.Combine(photos.Directory, Path.GetFileName(name));
    if (!File.Exists(path)) return Results.NotFound();
    ctx.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
    return Results.File(path, PhotoStore.ContentType(path));
});

// Photo upload as a plain HTTP request (see wwwroot/photo-upload.js). The custom header can't be
// sent cross-site without a CORS preflight, and the auth cookie is SameSite=Lax, which blocks CSRF.
app.MapPost("/photos/upload", async (HttpContext ctx, PhotoStore photos) =>
{
    if (!ctx.Request.Headers.ContainsKey("X-Requested-With")) return Results.BadRequest("Missing header.");
    const int maxBytes = 10 * 1024 * 1024;
    using var buffer = new MemoryStream();
    var chunk = new byte[81920];
    int read;
    while ((read = await ctx.Request.Body.ReadAsync(chunk, ctx.RequestAborted)) > 0)
    {
        buffer.Write(chunk, 0, read);
        if (buffer.Length > maxBytes) return Results.BadRequest("That photo is too large (10 MB max).");
    }
    var ext = PhotoStore.SniffExtension(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    if (ext is null) return Results.BadRequest("That file isn't a JPEG, PNG or WebP image.");
    buffer.Position = 0;
    return Results.Ok(new { name = await photos.SaveAsync(buffer, ext) });
}).DisableAntiforgery();

app.MapPost("/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("/login");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();
return 0;
