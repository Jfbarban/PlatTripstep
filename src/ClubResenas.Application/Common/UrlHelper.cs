namespace ClubResenas.Application.Common;

public static class UrlHelper
{
    /// <summary>Un valor vacío es válido (significa "sin enlace").</summary>
    public static bool EsHttpValida(string? url, int maxLongitud)
    {
        if (string.IsNullOrWhiteSpace(url)) return true;

        var limpia = url.Trim();
        return limpia.Length <= maxLongitud
            && Uri.TryCreate(limpia, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}