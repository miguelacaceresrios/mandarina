using Mandarina.Core;
using Mandarina.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Mandarina.Web.Pages;

public sealed class SitioModel(SiteStore sites) : PageModel
{
    public SiteView View { get; private set; } = null!;

    public string Description => View.Content.Sections.OfType<CoverSection>().FirstOrDefault(cover => !cover.Hidden)?.Text ?? View.Content.Name;

    public string? ShareImage => SiteRules.Photos(View.Content).FirstOrDefault() is { } photo
        ? $"{Request.Scheme}://{Request.Host}/foto/{photo.Id}" : null;

    /// <summary>La primera foto del negocio, que el navegador ya descargó para la portada.</summary>
    public string Icon => SiteRules.Photos(View.Content).FirstOrDefault() is { } photo ? $"/foto/{photo.Id}" : "/favicon.svg";

    public async Task<IActionResult> OnGetAsync(string slug)
    {
        var content = HttpContext.Items[ClientDomains.HostKey] is string host
            ? await sites.FindPublishedByHostAsync(host)
            : await sites.FindPublishedAsync(slug);
        if (content is null) return NotFound();

        View = new SiteView(content, Editing: false);
        return Page();
    }
}
