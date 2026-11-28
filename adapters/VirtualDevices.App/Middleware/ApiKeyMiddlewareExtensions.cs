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

        return app.Use(async (context, next) =>
        {
            if (context.Request.Path == "/" ||
                context.Request.Headers.TryGetValue("X-Api-Key", out var provided) && provided == apiKey)
            {
                await next();
                return;
            }

            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        });
    }
}
