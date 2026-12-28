using System.ComponentModel.DataAnnotations;
using Mandarina.Web.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Mandarina.Web.Pages;

public sealed class InvitacionModel(UserStore users) : PageModel
{
    public string? Email { get; private set; }

    [BindProperty, Required(ErrorMessage = "Escribe una contraseña.")]
    [StringLength(200, MinimumLength = UserStore.MinPasswordLength, ErrorMessage = "Debe tener al menos {2} letras o números.")]
    public string Password { get; set; } = "";

    public async Task OnGetAsync(string token) => Email = await users.InvitedEmailAsync(token);

    public async Task<IActionResult> OnPostAsync(string token)
    {
        Email = await users.InvitedEmailAsync(token);
        if (Email is null || !ModelState.IsValid) return Page();

        if (await users.AcceptAsync(token, Password) is not { } user)
        {
            Email = null;
            return Page();
        }

        await HttpContext.SignInAsync(Session.Create(user, CookieAuthenticationDefaults.AuthenticationScheme));
        return Redirect("/panel");
    }
}
