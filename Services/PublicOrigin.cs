using Microsoft.AspNetCore.Http;

namespace Calory.Services;

public static class PublicOrigin
{
    public static Uri Parse(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var origin) ||
            origin.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(origin.Host) ||
            !string.IsNullOrEmpty(origin.UserInfo) ||
            origin.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(origin.Query) ||
            !string.IsNullOrEmpty(origin.Fragment))
        {
            throw new InvalidOperationException(
                "Application:PublicOrigin must be an HTTPS origin without a path, query, or fragment.");
        }

        return origin;
    }

    public static void Apply(HttpRequest request, Uri origin)
    {
        request.Scheme = origin.Scheme;
        request.Host = origin.IsDefaultPort
            ? new HostString(origin.Host)
            : new HostString(origin.Host, origin.Port);
    }
}
