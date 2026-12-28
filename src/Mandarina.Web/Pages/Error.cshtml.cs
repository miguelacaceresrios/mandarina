using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Mandarina.Web.Pages;

[IgnoreAntiforgeryToken] // También atiende un envío que falló.
public sealed class ErrorModel : PageModel
{
    [BindProperty(SupportsGet = true)] public int Codigo { get; set; }

    public bool Missing => Codigo == 404;
    public bool TooMany => Codigo == 429;
}
