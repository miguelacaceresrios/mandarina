using Mandarina.Core;
using Mandarina.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Mandarina.Web.Pages;

public sealed class EditarModel(SiteStore sites) : PageModel
{
    public string Slug { get; private set; } = "";
    public Draft Draft { get; private set; } = null!;

    /// <summary>System.Text.Json escribe «&lt;» como \u003c, así que ningún texto puede cerrar la etiqueta script.</summary>
    public string ContentJson => SiteJson.Write(Draft.Content);

    public async Task<IActionResult> OnGetAsync(string slug)
    {
        if (await sites.FindDraftAsync(slug, User.OwnerFilter()) is not { } draft) return NotFound();
        (Slug, Draft) = (slug, draft);
        return Page();
    }

    /// <summary>Pinta un sitio sin guardarlo. Así el editor y el público usan exactamente la misma plantilla.</summary>
    public async Task<IActionResult> OnPostVistaAsync()
    {
        var (content, problem) = await EditorApi.ReadAsync(Request);
        return content is null ? BadRequest(new { mensaje = problem }) : Partial("_Site", new SiteView(content, Editing: true));
    }
}
