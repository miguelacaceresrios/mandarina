using System.Text.RegularExpressions;
using Mandarina.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Mandarina.Web.Pages.Panel;

public sealed partial class IndexModel(SiteStore sites, UserStore users) : PageModel
{
    public bool IsAdmin => User.IsInRole("admin");
    public List<SiteSummary> Sites { get; private set; } = [];
    public string? Problem { get; private set; }

    [TempData] public string? Invitation { get; set; }
    [TempData] public string? InvitedEmail { get; set; }

    public async Task OnGetAsync() => Sites = await sites.ListAsync(User.OwnerFilter());

    public async Task<IActionResult> OnPostDominioAsync(string slug, string? host)
    {
        if (!IsAdmin) return Forbid();
        if (await sites.FindDraftAsync(slug, null) is not { } site) return NotFound();

        host = ClientDomains.Normalize((host ?? "").Trim());
        Problem = !HostName().IsMatch(host) ? "Escribe solo el dominio, como minegocio.com."
            : host == ClientDomains.Normalize(Request.Host.Host) ? "Ese es el dominio de Mandarina."
            : await sites.AddDomainAsync(site.SiteId, host) ? null
            : "Ese dominio ya es de otro sitio.";
        if (Problem is null) return RedirectToPage();

        await OnGetAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostInvitarAsync(string slug)
    {
        if (!IsAdmin) return Forbid();
        if ((await sites.ListAsync(null)).Find(s => s.Slug == slug) is not { } site) return NotFound();
        if (await users.FindIdAsync(site.OwnerEmail) is not { } ownerId) return NotFound();

        Invitation = $"{Request.Scheme}://{Request.Host}/invitacion/{await users.InviteAsync(ownerId)}";
        InvitedEmail = site.OwnerEmail;
        return RedirectToPage();
    }

    [GeneratedRegex(@"\A([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}\z")] private static partial Regex HostName();
}
