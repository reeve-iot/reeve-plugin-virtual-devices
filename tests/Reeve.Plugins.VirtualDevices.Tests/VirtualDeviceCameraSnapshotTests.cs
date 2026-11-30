using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using VirtualDevices.App.Endpoints;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.Tests;

public sealed class VirtualDeviceCameraSnapshotTests
{
    private static VirtualDeviceUpsertRequest Device(string id, string type) => new(
        id, id, type, Online: true, JsonSerializer.SerializeToElement(new { }), null, null, [], null);

    private static int StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode ?? 0;

    [Fact]
    public void A_camera_serves_its_still_only_while_online_and_no_other_type_serves_one()
    {
        var store = new VirtualDeviceStore();
        store.Create(Device("cam", "Camera"));
        store.Create(Device("lamp", "Light"));

        var still = VirtualDeviceEndpointExtensions.GetCameraSnapshot("cam", store).Should().BeOfType<FileContentHttpResult>().Subject;
        still.ContentType.Should().Be("image/jpeg");
        still.FileContents.Length.Should().BePositive();
        StatusOf(VirtualDeviceEndpointExtensions.GetCameraSnapshot("lamp", store)).Should().Be(StatusCodes.Status404NotFound);
        StatusOf(VirtualDeviceEndpointExtensions.GetCameraSnapshot("ghost", store)).Should().Be(StatusCodes.Status404NotFound);

        store.SetAvailability("cam", false, out _);
        StatusOf(VirtualDeviceEndpointExtensions.GetCameraSnapshot("cam", store)).Should().Be(StatusCodes.Status503ServiceUnavailable);
    }
}
