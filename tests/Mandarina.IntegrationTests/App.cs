using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Mandarina.Core;
using Mandarina.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Mandarina.IntegrationTests;

/// <summary>La aplicación real sobre un PostgreSQL real. Solo se cambia el reloj.</summary>
public sealed class App : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@example.com";
    public const string Password = "solo-para-pruebas";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public FakeTime Time { get; } = new();
    public SiteStore Sites => Services.GetRequiredService<SiteStore>();
    public UserStore Users => Services.GetRequiredService<UserStore>();

    public async Task InitializeAsync() => await _postgres.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Mandarina", _postgres.GetConnectionString());
        builder.UseSetting("Admin:Email", AdminEmail);
        builder.UseSetting("Admin:Password", Password);
        builder.UseSetting("Demo:Seed", "true");
        builder.UseSetting("RateLimit:LoginsPerMinute", "1000");
        builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Time));
    }

    public HttpClient Visitor() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>Un sitio nuevo con su dueño, que ya puso contraseña.</summary>
    public async Task<(string Slug, string Email)> NewSiteAsync()
    {
        var slug = "sitio-" + Guid.NewGuid().ToString("n")[..8];
        var email = slug + "@example.com";
        var created = await Sites.CreateAsync(slug, StarterSites.Create("tienda", "Tienda " + slug), email);
        await Users.AcceptAsync(await Users.InviteAsync(created!.Value.OwnerId), Password);
        return (slug, email);
    }

    public async Task<HttpClient> LoginAsync(string email)
    {
        var client = Visitor();
        var answer = await client.PostAsync("/entrar", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email, ["Password"] = Password, ["__RequestVerificationToken"] = await FormTokenAsync(client, "/entrar")
        }));
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        return client;
    }

    public static async Task<string> FormTokenAsync(HttpClient client, string page) =>
        Regex.Match(await client.GetStringAsync(page), "__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

    /// <summary>Abre el editor y deja listo el código que piden las llamadas que cambian algo.</summary>
    public static async Task OpenEditorAsync(HttpClient client, string slug)
    {
        var html = await client.GetStringAsync($"/editar/{slug}");
        client.DefaultRequestHeaders.Remove("X-Antiforgery");
        client.DefaultRequestHeaders.Add("X-Antiforgery", WebUtility.HtmlDecode(Regex.Match(html, "data-antiforgery=\"([^\"]+)\"").Groups[1].Value));
    }

    public static Task<HttpResponseMessage> SaveAsync(HttpClient client, string slug, SiteContent content, int version) =>
        client.PutAsync($"/api/sitios/{slug}/borrador?version={version}", new StringContent(SiteJson.Write(content)));

    public static Task<HttpResponseMessage> PublishAsync(HttpClient client, string slug, int version) =>
        client.PostAsJsonAsync($"/api/sitios/{slug}/publicar", new { version });
}

public sealed class FakeTime : TimeProvider
{
    public TimeSpan Ahead { get; set; }

    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + Ahead;
}
