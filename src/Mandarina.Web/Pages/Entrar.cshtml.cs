using System.ComponentModel.DataAnnotations;
using Mandarina.Web.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Mandarina.Web.Pages;

public sealed class EntrarModel(UserStore users) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Escribe tu correo.")] public string Email { get; set; } = "";
    [BindProperty, Required(ErrorMessage = "Escribe tu contraseña.")] public string Password { get; set; } = "";

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl)
    {
        if (!ModelState.IsValid) return Page();

        if (await users.VerifyAsync(Email, Password) is not { } user)
        {
            ModelState.AddModelError("", "Correo o contraseña incorrectos.");
            return Page();
        }

        await HttpContext.SignInAsync(Session.Create(user, CookieAuthenticationDefaults.AuthenticationScheme));
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "/panel");
    }
}
