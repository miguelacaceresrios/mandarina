using Mandarina.Core;
using Mandarina.Web.Data;

namespace Mandarina.Web;

/// <summary>Un negocio inventado para mostrar el servicio. Se crea una sola vez y se puede editar como cualquier otro.</summary>
internal static class DemoSite
{
    private const string Address = "horno-norte";

    public static async Task SeedAsync(SiteStore sites, string ownerEmail)
    {
        var empty = StarterSites.Create("comida", "Horno Norte");
        if (await sites.CreateAsync(Address, empty, ownerEmail) is not { } created) return;

        async Task<Photo> PhotoAsync(string file, string alt)
        {
            var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Demo", file));
            var image = ImageFile.Read(bytes)!;
            return new Photo((await sites.AddPhotoAsync(created.SiteId, image, bytes))!, image.Width, image.Height, alt);
        }

        ListItem[] pizzas =
        [
            new() { Name = "Margarita", Detail = "Tomate, mozzarella y albahaca", Price = "$ 28.000" },
            new() { Name = "Pepperoni", Detail = "Doble pepperoni y orégano", Price = "$ 34.000" },
            new() { Name = "Cuatro quesos", Detail = "Mozzarella, azul, parmesano y campesino", Price = "$ 36.000" },
            new() { Name = "Hawaiana", Detail = "Jamón y piña asada en el horno", Price = "$ 32.000" },
            new() { Name = "Champiñón y tocineta", Detail = "Con cebolla caramelizada", Price = "$ 35.000" },
            new() { Name = "Vegetales al carbón", Detail = "Pimentón, calabacín, maíz y tomate seco", Price = "$ 31.000" }
        ];

        var content = empty with
        {
            Sections =
            [
                new CoverSection
                {
                    Title = "Pizza de masa lenta y horno de leña", Text = "La masa descansa dos días. La pizza está lista en tres minutos.",
                    Button = "Pedir por WhatsApp", Photo = await PhotoAsync("pizza.webp", "Pizza entera vista desde arriba, con pepperoni, albahaca y borde tostado")
                },
                new ListSection { Title = "La carta", Items = pizzas, Note = "Todas son de ocho porciones. Media y media, sin recargo." },
                new TextSection
                {
                    Title = "Por qué la masa tarda",
                    Body = "Usamos poca levadura y mucho tiempo. En dos días de nevera la harina hace su trabajo sola: el borde queda crocante, el centro suave y la pizza no cae pesada.\n\nPor eso cada noche hay un número fijo de masas. Cuando se acaban, cerramos el horno.",
                    Photo = await PhotoAsync("horno.webp", "Horno de ladrillo encendido con una pizza adentro")
                },
                new HoursSection
                {
                    Title = "Horario",
                    Days = [.. Enumerable.Range(0, 7).Select(day => day == 0 ? new DayHours() : new DayHours { Opens = "17:30", Closes = day is 4 or 5 ? "23:00" : "22:00" })]
                },
                new ContactSection { Title = "Pide o reserva", Text = "Escríbenos y te decimos cuánto se demora.", WhatsApp = "300 000 0000", Address = "Calle 12 # 8-40", Instagram = "horno.norte" }
            ]
        };

        await sites.SaveAsync(created.SiteId, content, version: 1);
        await sites.PublishAsync(created.SiteId, version: 2);
    }
}
