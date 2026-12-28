using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Mandarina.Core;

namespace Mandarina.IntegrationTests;

public sealed class SiteTests(App app) : IClassFixture<App>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 0, 40, 0, 0, 0, 30];

    [Fact]
    public async Task Lo_que_se_guarda_no_se_ve_hasta_publicar()
    {
        var (slug, email) = await app.NewSiteAsync();
        var owner = await app.LoginAsync(email);
        var visitor = app.Visitor();
        await App.OpenEditorAsync(owner, slug);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/s/{slug}")).StatusCode);

        var content = StarterSites.Create("tienda", "Primera versión");
        Assert.Equal(HttpStatusCode.OK, (await App.SaveAsync(owner, slug, content, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await App.PublishAsync(owner, slug, 2)).StatusCode);
        Assert.Contains("Primera versi", await visitor.GetStringAsync($"/s/{slug}"), StringComparison.Ordinal);

        await App.SaveAsync(owner, slug, content with { Name = "Segunda" }, 2);
        Assert.DoesNotContain("Segunda", await visitor.GetStringAsync($"/s/{slug}"), StringComparison.Ordinal);
        await App.PublishAsync(owner, slug, 3);
        Assert.Contains("Segunda", await visitor.GetStringAsync($"/s/{slug}"), StringComparison.Ordinal);

        // Volver a la primera la trae al borrador; el público la ve al publicar de nuevo.
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync($"/api/sitios/{slug}/versiones/1/restaurar", null)).StatusCode);
        Assert.Contains("Segunda", await visitor.GetStringAsync($"/s/{slug}"), StringComparison.Ordinal);
        await App.PublishAsync(owner, slug, 4);
        Assert.Contains("Primera versi", await visitor.GetStringAsync($"/s/{slug}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dos_pestanas_no_se_pisan()
    {
        var (slug, email) = await app.NewSiteAsync();
        var owner = await app.LoginAsync(email);
        await App.OpenEditorAsync(owner, slug);

        // Diez guardados a la vez que parten de la misma versión: entra uno solo.
        var content = StarterSites.Create("tienda", "Tienda");
        var answers = await Task.WhenAll(Enumerable.Range(0, 10).Select(n => App.SaveAsync(owner, slug, content with { Name = $"Pestaña {n}" }, 1)));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        Assert.Equal(9, answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.Conflict, (await App.PublishAsync(owner, slug, 1)).StatusCode);
    }

    [Fact]
    public async Task Un_dueno_no_toca_el_sitio_de_otro()
    {
        var (mine, email) = await app.NewSiteAsync();
        var (theirs, _) = await app.NewSiteAsync();
        var owner = await app.LoginAsync(email);
        await App.OpenEditorAsync(owner, mine);

        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/editar/{theirs}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await App.SaveAsync(owner, theirs, StarterSites.Create("tienda", "x"), 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await App.PublishAsync(owner, theirs, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/sitios/{theirs}/versiones")).StatusCode);
        Assert.DoesNotContain(theirs, await owner.GetStringAsync("/panel"), StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.OK, (await owner.GetAsync("/panel/nuevo")).StatusCode);
    }

    [Fact]
    public async Task Sin_sesion_o_sin_el_codigo_del_formulario_no_se_cambia_nada()
    {
        var (slug, email) = await app.NewSiteAsync();
        var content = StarterSites.Create("tienda", "x");
        Assert.NotEqual(HttpStatusCode.OK, (await App.SaveAsync(app.Visitor(), slug, content, 1)).StatusCode);

        var owner = await app.LoginAsync(email); // Con sesión, pero sin abrir el editor.
        Assert.Equal(HttpStatusCode.BadRequest, (await App.SaveAsync(owner, slug, content, 1)).StatusCode);
        Assert.Equal(1, (await app.Sites.FindDraftAsync(slug, null))!.Version);
    }

    [Fact]
    public async Task Lo_que_escribe_el_dueno_nunca_se_vuelve_codigo()
    {
        const string attack = "</script><script>alert(1)</script>\" onclick=\"x";
        var (slug, email) = await app.NewSiteAsync();
        var owner = await app.LoginAsync(email);
        await App.OpenEditorAsync(owner, slug);
        var content = new SiteContent { Name = "x", Sections = [new CoverSection { Title = attack, Text = attack }, new ListSection { Title = "Lista", Items = [new() { Name = attack }] }] };
        await App.SaveAsync(owner, slug, content, 1);
        await App.PublishAsync(owner, slug, 2);

        foreach (var html in new[] { await owner.GetStringAsync($"/s/{slug}"), await owner.GetStringAsync($"/editar/{slug}") })
        {
            Assert.DoesNotContain("<script>alert", html, StringComparison.Ordinal);
            Assert.DoesNotContain("\" onclick=\"x", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Fotos_solo_de_verdad_y_solo_las_propias()
    {
        var (slug, email) = await app.NewSiteAsync();
        var (other, otherEmail) = await app.NewSiteAsync();
        var owner = await app.LoginAsync(email);
        await App.OpenEditorAsync(owner, slug);

        var svg = new ByteArrayContent("<svg xmlns='http://www.w3.org/2000/svg' onload='alert(1)'/>"u8.ToArray());
        svg.Headers.ContentType = new MediaTypeHeaderValue("image/png"); // Miente sobre lo que es.
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync($"/api/sitios/{slug}/fotos", svg)).StatusCode);

        var photo = await (await owner.PostAsync($"/api/sitios/{slug}/fotos", new ByteArrayContent(Png))).Content.ReadFromJsonAsync<Photo>();
        Assert.Equal((40, 30), (photo!.Width, photo.Height));
        var served = await app.Visitor().GetAsync($"/foto/{photo.Id}");
        Assert.Equal("image/png", served.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Png, await served.Content.ReadAsByteArrayAsync());

        var content = new SiteContent { Name = "x", Sections = [new CoverSection { Photo = photo }] };
        Assert.Equal(HttpStatusCode.OK, (await App.SaveAsync(owner, slug, content, 1)).StatusCode);

        var stranger = await app.LoginAsync(otherEmail);
        await App.OpenEditorAsync(stranger, other);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.SaveAsync(stranger, other, content, 1)).StatusCode);
    }

    [Fact]
    public async Task Una_invitacion_sirve_una_vez_y_vence()
    {
        var created = await app.Sites.CreateAsync("inv-" + Guid.NewGuid().ToString("n")[..8], StarterSites.Create("comida", "x"), $"{Guid.NewGuid():n}@example.com");
        var link = "/invitacion/" + await app.Users.InviteAsync(created!.Value.OwnerId);
        var client = app.Visitor();
        var token = await App.FormTokenAsync(client, link);

        async Task<HttpResponseMessage> Accept(string password) => await client.PostAsync(link, new FormUrlEncodedContent(
            new Dictionary<string, string> { ["Password"] = password, ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.OK, (await Accept("corta")).StatusCode); // Se queda en la página con el error.
        Assert.Equal(HttpStatusCode.Redirect, (await Accept(App.Password)).StatusCode);
        Assert.Contains("ya no sirve", await app.Visitor().GetStringAsync(link), StringComparison.Ordinal);

        var late = await app.Users.InviteAsync(created.Value.OwnerId);
        app.Time.Ahead = TimeSpan.FromDays(8);
        try { Assert.Null(await app.Users.AcceptAsync(late, App.Password)); }
        finally { app.Time.Ahead = TimeSpan.Zero; }
    }

    [Fact]
    public async Task Por_el_dominio_del_cliente_solo_se_ve_su_sitio()
    {
        var (slug, email) = await app.NewSiteAsync();
        var host = slug + ".com";
        var site = (await app.Sites.FindDraftAsync(slug, null))!;
        await app.Sites.PublishAsync(site.SiteId, 1);
        Assert.True(await app.Sites.AddDomainAsync(site.SiteId, host));

        var (other, _) = await app.NewSiteAsync();
        Assert.False(await app.Sites.AddDomainAsync((await app.Sites.FindDraftAsync(other, null))!.SiteId, host));

        async Task<HttpResponseMessage> Get(string at, string path)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Host = at;
            return await app.Visitor().SendAsync(request);
        }

        Assert.Contains(slug, await (await Get(host, "/")).Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await Get("www." + host, "/")).StatusCode);
        foreach (var path in new[] { "/entrar", "/panel", "/s/horno-norte", $"/editar/{slug}" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Get(host, path)).StatusCode);
        }
    }

    [Fact]
    public async Task El_administrador_crea_un_sitio_y_recibe_el_enlace_para_el_dueno()
    {
        var admin = await app.LoginAsync(App.AdminEmail);
        var name = "Café Ñandú " + Guid.NewGuid().ToString("n")[..6];
        var answer = await admin.PostAsync("/panel/nuevo", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = name, ["OwnerEmail"] = "Duena@Example.com", ["Starter"] = "comida",
            ["__RequestVerificationToken"] = await App.FormTokenAsync(admin, "/panel/nuevo")
        }));

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        var panel = await admin.GetStringAsync("/panel");
        Assert.Contains("/invitacion/", panel, StringComparison.Ordinal);
        Assert.Contains($"/editar/{Slug.From(name)}", panel, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_ejemplo_se_publica_solo_con_sus_fotos()
    {
        var html = await app.Visitor().GetStringAsync("/s/horno-norte");
        Assert.Contains("Margarita", html, StringComparison.Ordinal);
        Assert.Contains("https://wa.me/573000000000", html, StringComparison.Ordinal);
        Assert.Contains("Martes a jueves", html, StringComparison.Ordinal);
        Assert.DoesNotContain("contenteditable", html, StringComparison.Ordinal);
    }
}
