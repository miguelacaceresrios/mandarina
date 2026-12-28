using System.ComponentModel.DataAnnotations;
using Mandarina.Core;
using Mandarina.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Mandarina.Web.Pages.Panel;

[Authorize(Roles = "admin")]
public sealed class NuevoModel(SiteStore sites, UserStore users) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Escribe el nombre del negocio."), StringLength(60, ErrorMessage = "El nombre es muy largo.")]
    public string Name { get; set; } = "";

    [BindProperty, Required(ErrorMessage = "Escribe el correo del dueño."), EmailAddress(ErrorMessage = "Ese correo no es válido."), StringLength(254)]
    public string OwnerEmail { get; set; } = "";

    [BindProperty] public string Starter { get; set; } = "comida";

    [TempData] public string? Invitation { get; set; }
    [TempData] public string? InvitedEmail { get; set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var slug = Slug.From(Name);
        if (slug.Length == 0) ModelState.AddModelError(nameof(Name), "El nombre necesita al menos una letra o un número.");
        if (!StarterSites.Names.ContainsKey(Starter)) ModelState.AddModelError(nameof(Starter), "Elige con qué empezar.");
        if (!ModelState.IsValid) return Page();

        var content = StarterSites.Create(Starter, Name.Trim());
        // Si la dirección está ocupada prueba con -2, -3…
        for (var n = 1; n <= 50; n++)
        {
            var suffix = n == 1 ? "" : $"-{n}";
            var free = slug[..Math.Min(slug.Length, Slug.MaxLength - suffix.Length)].TrimEnd('-') + suffix;
            if (await sites.CreateAsync(free, content, OwnerEmail) is not { } created) continue;

            if (!await users.HasPasswordAsync(created.OwnerId))
            {
                Invitation = $"{Request.Scheme}://{Request.Host}/invitacion/{await users.InviteAsync(created.OwnerId)}";
                InvitedEmail = UserStore.Normalize(OwnerEmail);
            }

            return Redirect("/panel");
        }

        ModelState.AddModelError(nameof(Name), "Ya hay muchos sitios con ese nombre. Agrega algo que lo distinga.");
        return Page();
    }
}
