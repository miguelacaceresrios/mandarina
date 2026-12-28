using System.Text.Json;
using Mandarina.Core;
using Mandarina.Web.Data;
using Microsoft.AspNetCore.Antiforgery;

namespace Mandarina.Web;

/// <summary>Lo que el editor le pide al servidor. Cada llamada comprueba que el sitio sea de quien la hace.</summary>
internal static class EditorApi
{
    private const int MaxPhotoBytes = 5 * 1024 * 1024;

    public sealed record PublishRequest(int Version);

    public static void MapEditor(this WebApplication app)
    {
        app.MapGet("/foto/{id}", async (string id, SiteStore sites, HttpContext context) =>
        {
            if (await sites.FindPhotoAsync(id) is not { } photo) return Results.NotFound();
            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable"; // Otra foto tiene otro id.
            return Results.Bytes(photo.Bytes, photo.ContentType);
        });

        var api = app.MapGroup("/api/sitios/{slug}").RequireAuthorization().AddEndpointFilter(async (call, next) =>
        {
            var context = call.HttpContext;
            if (!HttpMethods.IsGet(context.Request.Method)
                && !await context.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(context))
            {
                return Fail("Recarga la página e inténtalo de nuevo.", 400);
            }

            return await next(call);
        });

        api.MapPut("/borrador", async (string slug, int version, HttpContext context, SiteStore sites) =>
        {
            if (await Own(slug, context, sites) is not { } draft) return Results.NotFound();
            var (content, problem) = await ReadAsync(context.Request);
            if (content is null) return Fail(problem!, 400);

            return await sites.SaveAsync(draft.SiteId, content, version) switch
            {
                SaveOutcome.Saved => Results.Ok(new { version = version + 1 }),
                SaveOutcome.ForeignPhoto => Fail("Una foto no es de este sitio.", 400),
                _ => Fail("Este sitio se cambió en otra pestaña. Recarga para ver lo último.", 409)
            };
        });

        api.MapPost("/publicar", async (string slug, PublishRequest request, HttpContext context, SiteStore sites) =>
            await Own(slug, context, sites) is not { } draft ? Results.NotFound()
            : await sites.PublishAsync(draft.SiteId, request.Version) ? Results.NoContent()
            : Fail("Este sitio se cambió en otra pestaña. Recarga antes de publicar.", 409));

        api.MapGet("/versiones", async (string slug, HttpContext context, SiteStore sites) =>
            await Own(slug, context, sites) is { } draft
                ? Results.Ok(new { actual = draft.PublishedNumber, versiones = await sites.ReleasesAsync(draft.SiteId) })
                : Results.NotFound());

        api.MapPost("/versiones/{number:int}/restaurar", async (string slug, int number, HttpContext context, SiteStore sites) =>
            await Own(slug, context, sites) is { } draft && await sites.RestoreAsync(draft.SiteId, number)
                ? Results.NoContent() : Results.NotFound());

        api.MapPost("/fotos", async (string slug, HttpContext context, SiteStore sites) =>
        {
            if (await Own(slug, context, sites) is not { } draft) return Results.NotFound();
            if (context.Request.ContentLength is null or > MaxPhotoBytes) return Fail("La foto pesa más de 5 MB.", 413);

            using var body = new MemoryStream();
            await context.Request.Body.CopyToAsync(body);
            var bytes = body.ToArray();
            if (ImageFile.Read(bytes) is not { } image) return Fail("Solo sirven fotos JPG, PNG o WebP.", 400);

            return await sites.AddPhotoAsync(draft.SiteId, image, bytes) is { } id
                ? Results.Ok(new Photo(id, image.Width, image.Height, ""))
                : Fail($"Un sitio guarda máximo {SiteStore.MaxPhotosPerSite} fotos.", 409);
        });
    }

    /// <summary>Lee y revisa el sitio que manda el editor.</summary>
    public static async Task<(SiteContent? Content, string? Problem)> ReadAsync(HttpRequest request)
    {
        try
        {
            using var reader = new StreamReader(request.Body);
            var content = SiteJson.Read(await reader.ReadToEndAsync());
            return SiteRules.FindProblem(content) is { } problem ? (null, problem) : (content, null);
        }
        catch (JsonException)
        {
            return (null, "El contenido no se entiende.");
        }
    }

    private static Task<Draft?> Own(string slug, HttpContext context, SiteStore sites) =>
        sites.FindDraftAsync(slug, context.User.OwnerFilter());

    private static IResult Fail(string message, int status) => Results.Json(new { mensaje = message }, statusCode: status);
}
