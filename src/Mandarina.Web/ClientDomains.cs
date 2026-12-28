using Mandarina.Web.Data;

namespace Mandarina.Web;

/// <summary>
/// Cuando alguien entra por el dominio de un cliente ve solo ese sitio. El panel y el acceso
/// no existen ahí: siguen en el dominio de Mandarina.
/// </summary>
public sealed class ClientDomains(RequestDelegate next, SiteStore sites)
{
    public const string HostKey = "dominio-de-cliente";

    private static readonly string[] Shared = ["/css", "/fonts", "/foto"];

    public async Task InvokeAsync(HttpContext context)
    {
        var host = Normalize(context.Request.Host.Host);
        if (await sites.IsClientHostAsync(host))
        {
            if (context.Request.Path == "/")
            {
                context.Items[HostKey] = host;
                context.Request.Path = "/s/dominio";
            }
            else if (!Shared.Any(prefix => context.Request.Path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
        }

        await next(context);
    }

    public static string Normalize(string host)
    {
        host = host.ToLowerInvariant();
        return host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
    }
}
