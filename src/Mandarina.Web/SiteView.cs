using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Mandarina.Core;
using Microsoft.AspNetCore.Html;

namespace Mandarina.Web;

/// <summary>Un sitio listo para pintarse. La misma vista sirve para el público y para el editor.</summary>
public sealed record SiteView(SiteContent Content, bool Editing)
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-CO");

    public static readonly string[] DayNames = ["Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo"];

    /// <summary>Un texto vacío no deja hueco en el sitio, pero en el editor sí se ve, para poder escribirlo.</summary>
    public bool Shows(string text) => Editing || !string.IsNullOrWhiteSpace(text);

    /// <summary>En el editor, marca dónde vive un texto dentro del documento. Para el público no agrega nada.</summary>
    public IHtmlContent Edit(string path, string hint, bool lines = false)
    {
        if (!Editing) return HtmlString.Empty;
        // Sin «role»: un título editable debe seguir siendo un título para el lector de pantalla.
        return new HtmlString(
            $"contenteditable=\"plaintext-only\" data-edit=\"{HtmlEncoder.Default.Encode(path)}\" "
            + $"data-hint=\"{HtmlEncoder.Default.Encode(hint)}\"{(lines ? " data-lines" : "")}");
    }

    /// <summary>A dónde lleva el botón de la portada: a WhatsApp si hay número, y si no a la sección de contacto.</summary>
    public string ButtonTarget
    {
        get
        {
            var number = Content.Sections.OfType<ContactSection>().Where(c => !c.Hidden).Select(c => SiteRules.WhatsAppNumber(c.WhatsApp)).FirstOrDefault(n => n is not null);
            return number is null ? "#" + Anchor(Content.Sections.ToList().FindIndex(s => s is ContactSection)) : WhatsAppLink(number);
        }
    }

    public static string WhatsAppLink(string number) => "https://wa.me/" + number;

    public static string Anchor(int index) => string.Create(CultureInfo.InvariantCulture, $"seccion-{index + 1}");

    /// <summary>Los colores del sitio. Los valores ya pasaron por <see cref="SiteRules"/>.</summary>
    public IReadOnlyDictionary<string, string> Colors
    {
        get
        {
            var accent = Content.Style.Accent;
            var paper = Content.Style.Paper switch { "noche" => "#141414", "tinte" => Ink.Tint(accent), _ => "#ffffff" };
            return new Dictionary<string, string>
            {
                ["--accent"] = accent,
                ["--on-accent"] = Ink.On(accent),
                ["--accent-text"] = Ink.ForText(accent, paper),
                ["--paper"] = paper,
                ["--ink"] = Content.Style.Paper == "noche" ? "#f3f1ee" : "#1c1a18"
            };
        }
    }

    public string ColorsCss => ".site{" + string.Concat(Colors.Select(color => $"{color.Key}:{color.Value};")) + "}";

    public string ColorsJson => JsonSerializer.Serialize(Colors);

    /// <summary>«Lunes a viernes», «8:00 a. m. – 6:00 p. m.»: junta los días seguidos con el mismo horario.</summary>
    public static IEnumerable<(string Days, string Hours)> Group(IReadOnlyList<DayHours> days)
    {
        for (var first = 0; first < days.Count;)
        {
            var last = first;
            while (last + 1 < days.Count && days[last + 1] == days[first]) last++;

            var name = (last - first) switch
            {
                0 => DayNames[first],
                1 => $"{DayNames[first]} y {DayNames[last].ToLower(Spanish)}",
                6 => "Todos los días",
                _ => $"{DayNames[first]} a {DayNames[last].ToLower(Spanish)}"
            };
            yield return (name, days[first].Closed ? "Cerrado" : $"{Hour(days[first].Opens)} – {Hour(days[first].Closes)}");
            first = last + 1;
        }
    }

    // Escrito a mano: el «a. m.» cambia entre versiones de las tablas de idioma del sistema.
    private static string Hour(string text)
    {
        var time = TimeOnly.ParseExact(text, "HH:mm", CultureInfo.InvariantCulture);
        return string.Create(CultureInfo.InvariantCulture, $"{(time.Hour + 11) % 12 + 1}:{time.Minute:00} {(time.Hour < 12 ? "a. m." : "p. m.")}");
    }

    public static string KindName(Section section) => section switch
    {
        CoverSection => "Portada",
        TextSection => "Texto",
        ListSection => "Lista con precios",
        GallerySection => "Fotos",
        HoursSection => "Horario",
        _ => "Contacto"
    };
}
