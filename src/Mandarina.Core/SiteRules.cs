using System.Globalization;
using System.Text.RegularExpressions;

namespace Mandarina.Core;

/// <summary>
/// Lo que un sitio puede contener. El editor ya guía al dueño; esto protege al servidor
/// de cualquier otra cosa que llegue a la API.
/// </summary>
public static partial class SiteRules
{
    public const int MaxSections = 20;
    public const int MaxItems = 120;
    public const int MaxPhotos = 24;

    public static readonly IReadOnlyList<string> Papers = ["claro", "tinte", "noche"];
    public static readonly IReadOnlyList<string> Types = ["cercana", "clasica", "directa"];

    /// <summary>Devuelve el primer problema, listo para mostrarlo, o null si todo está bien.</summary>
    public static string? FindProblem(SiteContent site)
    {
        if (string.IsNullOrWhiteSpace(site.Name)) return "El sitio necesita un nombre.";
        if (TooLong(site.Name, 60)) return "El nombre es muy largo.";
        if (!HexColor().IsMatch(site.Style.Accent)) return "El color no es válido.";
        if (!Papers.Contains(site.Style.Paper)) return "Ese fondo no existe.";
        if (!Types.Contains(site.Style.Type)) return "Esa letra no existe.";
        if (site.Sections.Count > MaxSections) return $"Un sitio lleva máximo {MaxSections} secciones.";

        return site.Sections.Select(FindProblem).FirstOrDefault(problem => problem is not null);
    }

    private static string? FindProblem(Section section)
    {
        if (TooLong(section.Title, 120)) return "Hay un título muy largo.";

        return section switch
        {
            CoverSection s when TooLong(s.Text, 400) || TooLong(s.Button, 40) => "Un texto de la portada es muy largo.",
            CoverSection { Photo: { } photo } => FindProblem(photo),
            TextSection s when TooLong(s.Body, 4000) => "Un texto es muy largo.",
            TextSection { Photo: { } photo } => FindProblem(photo),
            ListSection s when TooLong(s.Note, 400) => "La nota de una lista es muy larga.",
            ListSection s when s.Items.Count > MaxItems => $"Una lista lleva máximo {MaxItems} renglones.",
            ListSection s when s.Items.Any(i => TooLong(i.Name, 120) || TooLong(i.Detail, 300) || TooLong(i.Price, 40)) => "Un renglón de la lista es muy largo.",
            GallerySection s when s.Photos.Count > MaxPhotos => $"Una galería lleva máximo {MaxPhotos} fotos.",
            GallerySection s => s.Photos.Select(FindProblem).FirstOrDefault(problem => problem is not null),
            HoursSection s when s.Days.Count != 7 => "El horario debe tener los siete días.",
            HoursSection s when !s.Days.All(IsValid) => "Hay una hora incompleta en el horario.",
            ContactSection s => FindProblem(s),
            _ => null
        };
    }

    private static string? FindProblem(Photo photo) =>
        !PhotoId().IsMatch(photo.Id) || photo.Width is < 1 or > 10_000 || photo.Height is < 1 or > 10_000 ? "Una foto no es válida."
        : TooLong(photo.Alt, 200) ? "La descripción de una foto es muy larga."
        : null;

    private static string? FindProblem(ContactSection contact)
    {
        if (TooLong(contact.Text, 400) || TooLong(contact.Address, 200)) return "Un texto del contacto es muy largo.";
        if (contact.WhatsApp.Length > 0 && WhatsAppNumber(contact.WhatsApp) is null) return "El número de WhatsApp no es válido.";
        if (contact.Email.Length > 0 && (TooLong(contact.Email, 254) || !Email().IsMatch(contact.Email))) return "El correo no es válido.";
        if (contact.Instagram.Length > 0 && !InstagramUser().IsMatch(contact.Instagram)) return "El usuario de Instagram no es válido.";
        return null;
    }

    private static bool IsValid(DayHours day) => day.Closed || (IsTime(day.Opens) && IsTime(day.Closes));

    private static bool IsTime(string text) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    /// <summary>
    /// El número como lo pide wa.me: solo dígitos y con país. Un celular colombiano
    /// de diez dígitos recibe el 57. Null si no parece un número.
    /// </summary>
    public static string? WhatsAppNumber(string text)
    {
        if (!PhoneText().IsMatch(text)) return null;
        var digits = string.Concat(text.Where(char.IsAsciiDigit));
        if (digits.Length == 10 && digits[0] == '3' && !text.TrimStart().StartsWith('+')) return "57" + digits;
        return digits.Length is >= 8 and <= 15 ? digits : null;
    }

    /// <summary>Todas las fotos que usa el sitio, para comprobar que son suyas.</summary>
    public static IEnumerable<Photo> Photos(SiteContent site) => site.Sections.SelectMany(section => section switch
    {
        CoverSection { Photo: { } photo } => [photo],
        TextSection { Photo: { } photo } => [photo],
        GallerySection gallery => gallery.Photos,
        _ => (IEnumerable<Photo>)[]
    });

    private static bool TooLong(string text, int max) => text.Length > max;

    [GeneratedRegex(@"\A#[0-9a-f]{6}\z")] private static partial Regex HexColor();
    [GeneratedRegex(@"\A[0-9a-f]{32}\z")] private static partial Regex PhotoId();
    [GeneratedRegex(@"\A[^@\s]+@[^@\s]+\.[^@\s]+\z")] private static partial Regex Email();
    [GeneratedRegex(@"\A[A-Za-z0-9._]{1,30}\z")] private static partial Regex InstagramUser();
    [GeneratedRegex(@"\A\+?[0-9 ().-]{7,24}\z")] private static partial Regex PhoneText();
}
