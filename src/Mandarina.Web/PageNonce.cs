using System.Security.Claims;
using System.Security.Cryptography;

namespace Mandarina.Web;

/// <summary>Autoriza la única hoja de estilos que va dentro de la página: los colores del sitio.</summary>
public sealed class PageNonce
{
    public string Value { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
}

public static class Session
{
    public static int UserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Null para el administrador: así las consultas no filtran por dueño.</summary>
    public static int? OwnerFilter(this ClaimsPrincipal user) => user.IsInRole("admin") ? null : user.UserId();

    public static ClaimsPrincipal Create(Data.User user, string scheme) => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, user.Email),
            .. user.IsAdmin ? (Claim[])[new Claim(ClaimTypes.Role, "admin")] : []
        ], scheme));
}
