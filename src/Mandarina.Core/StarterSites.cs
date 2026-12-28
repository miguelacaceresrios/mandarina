namespace Mandarina.Core;

/// <summary>Con qué empieza un sitio nuevo. Los textos entre corchetes son para que el dueño los cambie.</summary>
public static class StarterSites
{
    public static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
    {
        ["comida"] = "Restaurante o comida",
        ["servicios"] = "Servicios con cita",
        ["tienda"] = "Tienda"
    };

    public static SiteContent Create(string starter, string name) => starter switch
    {
        "comida" => Site(name, new() { Accent = "#c8401f", Type = "cercana" }, "La carta", "Cambios y agregados: pregunta por WhatsApp.",
            [new() { Name = "[Plato]", Detail = "[Qué lleva]", Price = "$ 0" }, new() { Name = "[Otro plato]", Detail = "[Qué lleva]", Price = "$ 0" }], "Pedir por WhatsApp"),
        "servicios" => Site(name, new() { Accent = "#1f5f8b", Type = "clasica" }, "Servicios", "",
            [new() { Name = "[Servicio]", Detail = "[Qué incluye y cuánto dura]", Price = "$ 0" }], "Pedir una cita"),
        "tienda" => Site(name, new() { Accent = "#2f6f4f", Type = "directa" }, "Productos", "Si no ves algo, pregunta: lo conseguimos.",
            [new() { Name = "[Producto]", Detail = "[Tamaño, marca o color]", Price = "$ 0" }], "Preguntar por WhatsApp"),
        _ => throw new ArgumentOutOfRangeException(nameof(starter), starter, "No existe ese punto de partida.")
    };

    private static SiteContent Site(string name, SiteStyle style, string listTitle, string note, ListItem[] items, string button) => new()
    {
        Name = name,
        Style = style,
        Sections =
        [
            new CoverSection { Title = name, Text = "[Qué haces y por qué te buscan, en una frase.]", Button = button },
            new ListSection { Title = listTitle, Note = note, Items = items },
            new TextSection { Title = "Quiénes somos", Body = "[Cuenta cómo empezó el negocio y qué cuidas más.]" },
            new HoursSection { Title = "Horario", Days = [.. Enumerable.Range(0, 7).Select(day => day == 6 ? new DayHours() : new DayHours { Opens = "08:00", Closes = "18:00" })] },
            new ContactSection { Title = "Contacto" }
        ]
    };
}
