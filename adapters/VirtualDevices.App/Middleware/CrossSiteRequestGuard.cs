using Microsoft.AspNetCore.Cors.Infrastructure;

namespace VirtualDevices.App.Middleware;

/// <summary>
/// Refuses state-changing requests that a browser sends on behalf of another site, so a web page open in a browser
/// that can reach the simulator cannot change its devices. Clients that are not browsers (curl, scripts, Reeve) send
/// neither <c>Sec-Fetch-Site</c> nor <c>Origin</c> and pass. Origins listed in
/// <c>VIRTUAL_DEVICES_ALLOWED_ORIGINS</c> pass and get a CORS policy.
/// </summary>
public static class CrossSiteRequestGuard
{
    public const string AllowedOriginsVariable = "VIRTUAL_DEVICES_ALLOWED_ORIGINS";

    public static IReadOnlySet<string> ReadAllowedOrigins(IConfiguration configuration)
    {
        var raw = configuration[AllowedOriginsVariable];
        var origins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return origins;
        }

        foreach (var entry in raw.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (NormalizeOrigin(entry) is not { } origin)
            {
                throw new InvalidOperationException(
                    $"{AllowedOriginsVariable} holds '{entry}', which is not an http or https origin such as https://example.com.");
            }

            origins.Add(origin);
        }

        return origins;
    }

    public static void AddAllowedOriginsCors(this IServiceCollection services, IReadOnlySet<string> allowedOrigins)
    {
        if (allowedOrigins.Count == 0)
        {
            return;
        }

        services.AddCors(options => options.AddDefaultPolicy(new CorsPolicyBuilder()
            .WithOrigins([.. allowedOrigins])
            .AllowAnyHeader()
            .AllowAnyMethod()
            .Build()));
    }

    public static IApplicationBuilder UseCrossSiteRequestGuard(this WebApplication app, IReadOnlySet<string> allowedOrigins)
    {
        if (allowedOrigins.Count > 0)
        {
            app.UseCors();
        }

        return app.Use(async (context, next) =>
        {
            if (IsAllowed(context.Request, allowedOrigins))
            {
                await next();
                return;
            }

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        });
    }

    internal static bool IsAllowed(HttpRequest request, IReadOnlySet<string> allowedOrigins)
    {
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
        {
            return true;
        }

        var origin = request.Headers.Origin.ToString();
        if (origin.Length > 0 && NormalizeOrigin(origin) is { } normalized && allowedOrigins.Contains(normalized))
        {
            return true;
        }

        var fetchSite = request.Headers["Sec-Fetch-Site"].ToString();
        if (fetchSite.Length > 0)
        {
            return string.Equals(fetchSite, "same-origin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fetchSite, "none", StringComparison.OrdinalIgnoreCase);
        }

        if (origin.Length == 0)
        {
            return true;
        }

        var self = NormalizeOrigin($"{request.Scheme}://{request.Host.Value}");
        return self is not null && string.Equals(NormalizeOrigin(origin), self, StringComparison.OrdinalIgnoreCase);
    }

    private static string? NormalizeOrigin(string value)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrEmpty(uri.Host)
            || uri.AbsolutePath is not ("/" or "")
            || uri.Query.Length > 0
            || uri.Fragment.Length > 0
            || uri.UserInfo.Length > 0)
        {
            return null;
        }

        // Browsers send an internationalised host in its punycode form, so compare that form.
        var host = uri.HostNameType == UriHostNameType.IPv6 ? uri.Host : uri.IdnHost;
        var port = uri.IsDefaultPort ? string.Empty : $":{uri.Port}";
        return $"{uri.Scheme}://{host}{port}".ToLowerInvariant();
    }
}
