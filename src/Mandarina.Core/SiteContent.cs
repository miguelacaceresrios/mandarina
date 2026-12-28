using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mandarina.Core;

/// <summary>Todo lo que el dueño puede cambiar de su sitio. Se guarda como un solo documento JSON.</summary>
public sealed record SiteContent
{
    public string Name { get; init; } = "";
    public SiteStyle Style { get; init; } = new();
    public IReadOnlyList<Section> Sections { get; init; } = [];
}

public sealed record SiteStyle
{
    public string Accent { get; init; } = "#c8401f";
    public string Paper { get; init; } = "claro";
    public string Type { get; init; } = "cercana";
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(CoverSection), "cover")]
[JsonDerivedType(typeof(TextSection), "text")]
[JsonDerivedType(typeof(ListSection), "list")]
[JsonDerivedType(typeof(GallerySection), "gallery")]
[JsonDerivedType(typeof(HoursSection), "hours")]
[JsonDerivedType(typeof(ContactSection), "contact")]
public abstract record Section
{
    public string Title { get; init; } = "";
    public bool Hidden { get; init; }
}

public sealed record CoverSection : Section
{
    public string Text { get; init; } = "";
    public string Button { get; init; } = "";
    public Photo? Photo { get; init; }
}

public sealed record TextSection : Section
{
    public string Body { get; init; } = "";
    public Photo? Photo { get; init; }
}

public sealed record ListSection : Section
{
    public string Note { get; init; } = "";
    public IReadOnlyList<ListItem> Items { get; init; } = [];
}

public sealed record ListItem
{
    public string Name { get; init; } = "";
    public string Detail { get; init; } = "";

    /// <summary>Es texto y no un número: «Desde $ 20.000» o «Según el tamaño» también valen.</summary>
    public string Price { get; init; } = "";
}

public sealed record GallerySection : Section
{
    public IReadOnlyList<Photo> Photos { get; init; } = [];
}

public sealed record HoursSection : Section
{
    /// <summary>Siempre siete, de lunes a domingo.</summary>
    public IReadOnlyList<DayHours> Days { get; init; } = [];
}

/// <summary>Horas como «08:00». Las dos vacías quieren decir cerrado.</summary>
public sealed record DayHours
{
    public string Opens { get; init; } = "";
    public string Closes { get; init; } = "";

    [JsonIgnore]
    public bool Closed => Opens.Length == 0 && Closes.Length == 0;
}

public sealed record ContactSection : Section
{
    public string Text { get; init; } = "";
    public string WhatsApp { get; init; } = "";
    public string Address { get; init; } = "";
    public string Email { get; init; } = "";
    public string Instagram { get; init; } = "";
}

/// <param name="Id">Identificador de la foto subida. Nunca una dirección externa.</param>
/// <param name="Alt">Qué se ve, para quien no puede verla.</param>
public sealed record Photo(string Id, int Width, int Height, string Alt);

public static class SiteJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        AllowOutOfOrderMetadataProperties = true, // jsonb no conserva el orden de las propiedades.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true
    };

    public static string Write(SiteContent content) => JsonSerializer.Serialize(content, Options);

    /// <exception cref="JsonException">El texto no es un sitio.</exception>
    public static SiteContent Read(string json)
    {
        var site = JsonSerializer.Deserialize<SiteContent>(json, Options);
        // El lector rechaza una propiedad en null, pero no un null dentro de una lista.
        return site is null || site.Sections.Any(HasHole) ? throw new JsonException("El documento está incompleto.") : site;
    }

    private static bool HasHole(Section? section) => section switch
    {
        null => true,
        ListSection list => list.Items.Any(item => item is null),
        GallerySection gallery => gallery.Photos.Any(photo => photo is null),
        HoursSection hours => hours.Days.Any(day => day is null),
        _ => false
    };
}
