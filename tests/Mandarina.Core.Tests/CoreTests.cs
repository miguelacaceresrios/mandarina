using System.Text.Json;

namespace Mandarina.Core.Tests;

public sealed class CoreTests
{
    private static SiteContent With(params Section[] sections) => new() { Name = "Prueba", Sections = sections };

    [Fact]
    public void Todo_punto_de_partida_es_un_sitio_valido_y_sobrevive_a_guardarse()
    {
        foreach (var starter in StarterSites.Names.Keys)
        {
            var site = StarterSites.Create(starter, "Mi negocio");
            Assert.Null(SiteRules.FindProblem(site));

            var json = SiteJson.Write(site);
            Assert.Equal(json, SiteJson.Write(SiteJson.Read(json)));
        }
    }

    [Theory]
    [InlineData("""{"name":"x","sections":[{"kind":"script","title":"x"}]}""")]      // tipo de sección inventado
    [InlineData("""{"name":"x","html":"<b>"}""")]                                    // propiedad que no existe
    [InlineData("""{"name":null}""")]
    [InlineData("""{"name":"x","sections":[null]}""")]
    [InlineData("""{"name":"x","sections":[{"kind":"list","items":[null]}]}""")]
    [InlineData("null")]
    public void Un_documento_que_no_es_un_sitio_se_rechaza(string json) =>
        Assert.Throws<JsonException>(() => SiteJson.Read(json));

    [Fact]
    public void Jsonb_cambia_el_orden_de_las_propiedades_y_aun_asi_se_lee()
    {
        var site = SiteJson.Read("""{"name":"x","sections":[{"title":"Hola","kind":"cover"}]}""");
        Assert.IsType<CoverSection>(Assert.Single(site.Sections));
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#FFF")]
    [InlineData("#c8401f;}body{display:none")] // el color termina dentro de una hoja de estilos
    [InlineData("#c8401f\n")]
    public void Solo_vale_un_color_exacto(string accent) =>
        Assert.NotNull(SiteRules.FindProblem(new SiteContent { Name = "x", Style = new() { Accent = accent } }));

    [Theory]
    [InlineData("https://otro.sitio/foto.jpg")]
    [InlineData("../../etc/passwd")]
    [InlineData("")]
    public void Una_foto_solo_puede_ser_una_subida(string id) =>
        Assert.NotNull(SiteRules.FindProblem(With(new CoverSection { Photo = new(id, 10, 10, "") })));

    [Theory]
    [InlineData("300 123 4567", "573001234567")]
    [InlineData("+57 300 123 4567", "573001234567")]
    [InlineData("+1 (555) 010-0199", "15550100199")]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("123", null)]
    public void Numero_de_whatsapp(string text, string? expected) => Assert.Equal(expected, SiteRules.WhatsAppNumber(text));

    [Fact]
    public void El_horario_pide_siete_dias_y_horas_completas()
    {
        var week = Enumerable.Repeat(new DayHours { Opens = "08:00", Closes = "17:30" }, 7).ToArray();
        Assert.Null(SiteRules.FindProblem(With(new HoursSection { Days = week })));
        Assert.NotNull(SiteRules.FindProblem(With(new HoursSection { Days = week[..6] })));

        week[2] = new DayHours { Opens = "08:00" };
        Assert.NotNull(SiteRules.FindProblem(With(new HoursSection { Days = week })));
    }

    [Theory]
    [InlineData("Pizzería Ñoño & Cía.", "pizzeria-nono-cia")]
    [InlineData("  ---  ", "")]
    public void Direccion_a_partir_del_nombre(string name, string expected) => Assert.Equal(expected, Slug.From(name));

    [Fact]
    public void Cualquier_color_deja_texto_legible()
    {
        for (var r = 0; r <= 255; r += 51)
        for (var g = 0; g <= 255; g += 51)
        for (var b = 0; b <= 255; b += 51)
        {
            var accent = $"#{r:x2}{g:x2}{b:x2}";
            Assert.True(Ink.Contrast(accent, Ink.On(accent)) >= 4.5, accent);
            foreach (var paper in new[] { "#ffffff", "#141414", Ink.Tint(accent) })
            {
                Assert.True(Ink.Contrast(Ink.ForText(accent, paper), paper) >= 4.5, $"{accent} sobre {paper}");
            }
        }
    }

    [Fact]
    public void Las_fotos_se_reconocen_por_sus_bytes()
    {
        byte[] png = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0, 0, 13, .. "IHDR"u8, 0, 0, 2, 0, 0, 0, 1, 0];
        Assert.Equal(new ImageFile("image/png", 512, 256), ImageFile.Read(png));

        byte[] jpeg = [0xff, 0xd8, 0xff, 0xe0, 0, 4, 1, 2, 0xff, 0xc2, 0, 17, 8, 0x01, 0x2c, 0x01, 0x90, 3, 0, 0, 0];
        Assert.Equal(new ImageFile("image/jpeg", 400, 300), ImageFile.Read(jpeg));

        Assert.Null(ImageFile.Read("<svg onload=alert(1)>"u8));
        Assert.Null(ImageFile.Read([0xff, 0xd8, 0xff, 0xe0, 0, 0]));
        Assert.Null(ImageFile.Read([]));
    }

    [Fact]
    public void Un_jpeg_danado_no_deja_el_lector_dando_vueltas()
    {
        // Un bloque de largo cero avanza dos bytes y nunca retrocede.
        var data = new byte[64];
        data[0] = 0xff; data[1] = 0xd8; data[2] = 0xff; data[3] = 0xe0;
        Assert.Null(ImageFile.Read(data));
    }
}
