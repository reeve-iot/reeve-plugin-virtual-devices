using System.Text.Json;
using VirtualDevices.App.Models;
using VirtualDevices.App.Pages;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.Endpoints;

public static class VirtualDeviceEndpointExtensions
{
    public static IEndpointRouteBuilder MapVirtualDeviceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/", () => Results.Content(PageHtml.Content, "text/html"));

        app.MapGet("/api/devices", (VirtualDeviceStore store) => store.GetAll());
        app.MapGet("/api/devices/{sourceId}", GetDevice);
        app.MapPost("/api/devices", CreateDevice);
        app.MapPut("/api/devices/{sourceId}", UpdateDevice);
        app.MapDelete("/api/devices/{sourceId}", DeleteDevice);
        app.MapPatch("/api/devices/{sourceId}/state", PatchDeviceState);
        app.MapPatch("/api/devices/{sourceId}/availability", SetDeviceAvailability);
        app.MapPost("/api/devices/{sourceId}/commands", RecordDeviceCommand);
        app.MapPost("/api/devices/{sourceId}/actions", FireDeviceAction);

        app.MapPost("/api/scenarios/import", ImportScenario);
        app.MapGet("/api/scenarios/export", (VirtualDeviceStore store) => new ScenarioRequest(store.GetAll()));
        app.MapPost("/api/reset", Reset);
        app.MapPost("/api/seed", Seed);
        app.MapGet("/api/events", StreamEvents);
        app.MapGet("/media/{sourceId}/snapshot.jpg", GetCameraSnapshot);

        return app;
    }

    public static IResult GetCameraSnapshot(string sourceId, VirtualDeviceStore store)
    {
        if (!store.TryGet(sourceId, out var device) || !string.Equals(device.DeviceType, "Camera", StringComparison.OrdinalIgnoreCase))
        {
            return Results.NotFound();
        }

        return device.Online ? Results.Bytes(CameraStill.Bytes, "image/jpeg") : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult GetDevice(string sourceId, VirtualDeviceStore store) =>
        store.TryGet(sourceId, out var device) ? Results.Ok(device) : Results.NotFound();

    private static async Task<IResult> CreateDevice(
        VirtualDeviceUpsertRequest request,
        VirtualDeviceStore store,
        VirtualDeviceEventBus events,
        CancellationToken cancellationToken)
    {
        if (!store.TryCreate(request, out var device))
        {
            return Results.Conflict($"Virtual device '{device.SourceId}' already exists.");
        }

        await events.PublishAsync(VirtualDeviceEvent.DeviceCreated(device), cancellationToken);
        return Results.Created($"/api/devices/{Uri.EscapeDataString(device.SourceId)}", device);
    }

    private static async Task<IResult> UpdateDevice(
        string sourceId,
        VirtualDeviceUpsertRequest request,
        VirtualDeviceStore store,
        VirtualDeviceEventBus events,
        CancellationToken cancellationToken)
    {
        if (!store.Update(sourceId, request, out var device))
        {
            return Results.NotFound();
        }

        await events.PublishAsync(VirtualDeviceEvent.DeviceUpdated(device), cancellationToken);
        return Results.Ok(device);
    }

    private static async Task<IResult> DeleteDevice(
        string sourceId,
        VirtualDeviceStore store,
        VirtualDeviceEventBus events,
        CancellationToken cancellationToken)
    {
        if (!store.Delete(sourceId))
        {
            return Results.NotFound();
        }

        await events.PublishAsync(VirtualDeviceEvent.DeviceDeleted(sourceId), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> PatchDeviceState(
        string sourceId,
        JsonElement body,
        VirtualDeviceStore store,
        VirtualDeviceEventBus events,
        CancellationToken cancellationToken)
    {
        var state = ExtractNestedObject(body, "state");
        if (state.ValueKind != JsonValueKind.Object)
        {
            return Results.BadRequest("State patch must be a JSON object.");
        }

        if (!store.PatchState(sourceId, state, out var device))
        {
            return Results.NotFound();
        }

        await events.PublishAsync(VirtualDeviceEvent.StateChanged(device), cancellationToken);
        return Results.Ok(device);
    }

    private static async Task<IResult> SetDeviceAvailability(
        string sourceId,
        AvailabilityRequest request,
        VirtualDeviceStore store,
        VirtualDeviceEventBus events,
        CancellationToken cancellationToken)
    {
        if (!store.SetAvailability(sourceId, request.Online, out var device))
        {
            return Results.NotFound();
        }

        await events.PublishAsync(VirtualDeviceEvent.AvailabilityChanged(device), cancellationToken);
        return Results.Ok(device);
    }

    private static async Task<IResult> RecordDeviceCommand(
        string sourceId,
        VirtualDeviceCommandRequest request,
        VirtualDeviceStore store,
        VirtualDeviceEventBus events,
        ILogger<VirtualDeviceStore> logger,
        CancellationToken cancellationToken)
    {
        if (logger.IsEnabled(LogLevel.Debug))
        {
            logger.LogDebug("VirtualDevices API RecordDeviceCommand: sourceId={SourceId}, command={Command}, payload={Payload}", sourceId, request.CommandName, request.PayloadJson?.GetRawText());
        }
        if (!store.RecordCommand(sourceId, request, out var device))
        {
            logger.LogWarning("VirtualDevices API RecordDeviceCommand: device not found for {SourceId}", sourceId);
            return Results.NotFound();
        }

        await events.PublishAsync(VirtualDeviceEvent.StateChanged(device), cancellationToken);
        return Results.Accepted($"/api/devices/{Uri.EscapeDataString(sourceId)}", device);
    }

    private static async Task<IResult> FireDeviceAction(
        string sourceId,
        ActionRequest request,
        VirtualDeviceStore store,
        VirtualDeviceEventBus events,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Action))
        {
            return Results.BadRequest("Action must be a non-empty string.");
        }

        if (!store.TrySynthesizeAction(sourceId, request.Action, out var synthesizedState))
        {
            return Results.NotFound();
        }

        await events.PublishAsync(VirtualDeviceEvent.ActionFired(sourceId, synthesizedState), cancellationToken);
        return Results.Accepted($"/api/devices/{Uri.EscapeDataString(sourceId)}");
    }

    private static async Task<IResult> ImportScenario(
        ScenarioRequest scenario,
        VirtualDeviceStore store,
        VirtualDeviceEventBus events,
        CancellationToken cancellationToken)
    {
        if (scenario.Devices is null)
        {
            return Results.BadRequest("A scenario needs a devices array.");
        }

        var (removed, imported) = store.ReplaceAll(scenario.Devices);
        await PublishDeletesAsync(removed, events, cancellationToken);

        foreach (var device in imported)
        {
            await events.PublishAsync(VirtualDeviceEvent.DeviceCreated(device), cancellationToken);
        }

        return Results.Ok(new ScenarioRequest(imported));
    }

    private static async Task<IResult> Reset(
        HttpContext context,
        VirtualDeviceStore store,
        VirtualDeviceEventBus events,
        CancellationToken cancellationToken)
    {
        var seed = bool.TryParse(context.Request.Query["seed"], out var shouldSeed) && shouldSeed;
        await PublishDeletesAsync(store.Reset(), events, cancellationToken);

        if (!seed)
        {
            return Results.Ok(new ScenarioRequest([]));
        }

        var seeded = store.Import(VirtualDeviceSeeds.Create());
        foreach (var device in seeded)
        {
            await events.PublishAsync(VirtualDeviceEvent.DeviceCreated(device), cancellationToken);
        }

        return Results.Ok(new ScenarioRequest(seeded));
    }

    private static async Task<IResult> Seed(
        VirtualDeviceStore store,
        VirtualDeviceEventBus events,
        CancellationToken cancellationToken)
    {
        var seeded = store.Import(VirtualDeviceSeeds.Create(), replaceExisting: false);
        foreach (var device in seeded)
        {
            await events.PublishAsync(VirtualDeviceEvent.DeviceCreated(device), cancellationToken);
        }

        return Results.Ok(new ScenarioRequest(store.GetAll()));
    }

    private static async Task StreamEvents(HttpContext context, VirtualDeviceEventBus events, CancellationToken cancellationToken)
    {
        context.Response.Headers.ContentType = "text/event-stream";
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers.Connection = "keep-alive";

        var reader = events.SubscribeLossy(VirtualDeviceLimits.EventStreamBufferSize);
        try
        {
            await foreach (var evt in reader.ReadAllAsync(cancellationToken))
            {
                await context.Response.WriteAsync($"event: {evt.Type}\n", cancellationToken);
                await context.Response.WriteAsync($"data: {JsonSerializer.Serialize(evt, VirtualJsonContext.Default.VirtualDeviceEvent)}\n\n", cancellationToken);
                await context.Response.Body.FlushAsync(cancellationToken);
            }
        }
        finally
        {
            events.Unsubscribe(reader);
        }
    }

    private static async Task PublishDeletesAsync(
        IEnumerable<string> sourceIds,
        VirtualDeviceEventBus events,
        CancellationToken cancellationToken)
    {
        foreach (var sourceId in sourceIds)
        {
            await events.PublishAsync(VirtualDeviceEvent.DeviceDeleted(sourceId), cancellationToken);
        }
    }

    private static JsonElement ExtractNestedObject(JsonElement body, string propertyName)
    {
        if (body.ValueKind == JsonValueKind.Object &&
            body.TryGetProperty(propertyName, out var nested) &&
            nested.ValueKind == JsonValueKind.Object)
        {
            return nested.Clone();
        }

        return body.Clone();
    }
}
