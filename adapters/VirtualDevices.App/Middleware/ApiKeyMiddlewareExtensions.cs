using System.Security.Cryptography;
using System.Text;

namespace VirtualDevices.App.Middleware;

public static class ApiKeyMiddlewareExtensions
{
    public static IApplicationBuilder UseVirtualDeviceApiKey(this WebApplication app)
    {
        var apiKey = app.Configuration["VirtualDevices:ApiKey"] ?? Environment.GetEnvironmentVariable("VIRTUAL_DEVICES_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return app;
        }

        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(apiKey));
        return app.Use(async (context, next) =>
        {
            if (context.Request.Path == "/" || HasKey(context.Request, expectedHash))
            {
                await next();
                return;
            }

            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        });
    }

    internal static bool HasKey(HttpRequest request, byte[] expectedHash)
    {
        if (!request.Headers.TryGetValue("X-Api-Key", out var provided) || provided.Count != 1 || provided[0] is not { } value)
        {
            return false;
        }

        // Compare digests in constant time, so neither the content nor the length of the key leaks through timing.
        return CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(value)), expectedHash);
    }
}
