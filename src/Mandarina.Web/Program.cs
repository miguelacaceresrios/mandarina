using System.Threading.RateLimiting;
using Dapper;
using Mandarina.Web;
using Mandarina.Web.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 6 * 1024 * 1024);

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(
    config.GetConnectionString("Mandarina") ?? throw new InvalidOperationException("Falta ConnectionStrings:Mandarina.")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<UserStore>();
builder.Services.AddSingleton<SiteStore>();
builder.Services.AddScoped<PageNonce>();

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Panel");
    options.Conventions.AuthorizePage("/Editar");
});
builder.Services.AddAntiforgery(options => options.HeaderName = "X-Antiforgery");
builder.Services.AddAuthorization();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/entrar";
    options.AccessDeniedPath = "/error";
    options.Cookie.Name = "mandarina";
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
});

if (config["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
{
    // Sin esto, cada despliegue cerraría la sesión de todos.
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

var loginsPerMinute = config.GetValue("RateLimit:LoginsPerMinute", 10);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        HttpMethods.IsPost(context.Request.Method) && context.Request.Path.StartsWithSegments("/entrar")
            ? RateLimitPartition.GetFixedWindowLimiter(
                $"{context.Connection.RemoteIpAddress}",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = loginsPerMinute, Window = TimeSpan.FromMinutes(1) })
            : RateLimitPartition.GetNoLimiter("libre"));
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
}

app.Use(async (context, next) =>
{
    var nonce = context.RequestServices.GetRequiredService<PageNonce>();
    var headers = context.Response.Headers;
    headers.ContentSecurityPolicy =
        $"default-src 'none'; style-src 'self' 'nonce-{nonce.Value}'; script-src 'self'; img-src 'self'; font-src 'self'; "
        + "connect-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "same-origin"; // El enlace de una invitación no debe salir del sitio.
    await next();
});

app.UseMiddleware<ClientDomains>();
app.UseStatusCodePagesWithReExecute("/error", "?codigo={0}");
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapEditor();
app.MapGet("/salud", async (NpgsqlDataSource db) =>
{
    try
    {
        await using var connection = await db.OpenConnectionAsync();
        await connection.ExecuteAsync("select 1");
        return Results.Ok(new { estado = "bien" });
    }
    catch (NpgsqlException)
    {
        return Results.Json(new { estado = "sin base de datos" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

await Migrator.RunAsync(app.Services.GetRequiredService<NpgsqlDataSource>());

if (config["Admin:Email"] is { Length: > 0 } adminEmail && config["Admin:Password"] is { Length: > 0 } adminPassword)
{
    if (adminPassword.Length < UserStore.MinPasswordLength)
    {
        throw new InvalidOperationException($"Admin:Password debe tener al menos {UserStore.MinPasswordLength} caracteres.");
    }

    await app.Services.GetRequiredService<UserStore>().EnsureAdminAsync(adminEmail, adminPassword);

    if (config.GetValue<bool>("Demo:Seed"))
    {
        await DemoSite.SeedAsync(app.Services.GetRequiredService<SiteStore>(), adminEmail);
    }
}

await app.RunAsync();

public partial class Program;
