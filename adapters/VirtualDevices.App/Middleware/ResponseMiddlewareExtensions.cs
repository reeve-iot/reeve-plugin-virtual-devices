using VirtualDevices.App.Services;

namespace VirtualDevices.App.Middleware;

public static class ResponseMiddlewareExtensions
{
    /// <summary>
    /// Forbids framing, so another site cannot load the web UI in a frame and trick a click on Reset or Delete (the
    /// framed page's own requests are same-origin and pass the cross-site guard), and turns off content sniffing.
    /// </summary>
    public static IApplicationBuilder UseVirtualDeviceSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XFrameOptions = "DENY";
            headers.ContentSecurityPolicy = "frame-ancestors 'none'";
            headers.XContentTypeOptions = "nosniff";
            await next();
        });

    /// <summary>Answers 413 when a change would make a device larger than <see cref="VirtualDeviceLimits.MaxDeviceBytes"/>.</summary>
    public static IApplicationBuilder UseVirtualDeviceTooLargeResponse(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            try
            {
                await next();
            }
            catch (VirtualDeviceTooLargeException ex) when (!context.Response.HasStarted)
            {
                context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                context.Response.ContentType = "text/plain; charset=utf-8";
                await context.Response.WriteAsync(ex.Message);
            }
        });
}
