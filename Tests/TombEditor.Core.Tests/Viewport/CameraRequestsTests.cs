using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Viewport;

/// <summary>
/// The camera requests of the program: a request made on the registered service reaches the 3D view that attached itself, the last one to attach, and none reaches a view that
/// detached; a reset of the camera is announced after the view did it.
/// </summary>
[TestClass]
public sealed class CameraRequestsTests
{
    [TestMethod]
    public void ARequestReachesTheAttachedView_AndNothingHappensWithoutOne()
    {
        using ServiceProvider services = new ServiceCollection().AddTombEditorMessenger().AddTombEditorViewport()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        var requests = services.GetRequiredService<ICameraRequests>();
        var view = new RecordingCameraView();

        requests.ResetCamera();
        Assert.IsNull(requests.ViewCamera);

        using (services.GetRequiredService<CameraRequests>().Attach(view))
        {
            requests.ResetCamera(true);
            requests.MoveCameraToSector(new VectorInt2(2, 3));
            requests.ToggleFlyMode(true);
            requests.ToggleCameraPreview(false);

            Assert.AreSame(view.ViewCamera, requests.ViewCamera);
        }

        requests.ToggleFlyMode(false);

        CollectionAssert.AreEqual(new[] { "reset True", "sector 2 3", "fly True", "preview False" }, view.Requests);
        Assert.IsNull(requests.ViewCamera);
    }

    [TestMethod]
    public void AResetIsAnnouncedAfterTheViewDidIt_AndAlsoWithoutAView()
    {
        using ServiceProvider services = new ServiceCollection().AddTombEditorMessenger().AddTombEditorViewport()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        var requests = services.GetRequiredService<ICameraRequests>();
        var view = new RecordingCameraView();
        var announced = new List<string>();
        var room = new Room(Level.CreateSimpleLevel(), 4, 4, Vector3.One, "Framed");

        services.GetRequiredService<IMessenger>().Register<List<string>, CameraResetMessage>(announced, (log, message) =>
            log.Add($"{message.NewCamera} {message.Room?.Name ?? "selected"} after {view.Requests.Count} requests"));

        requests.ResetCamera(true);

        using (services.GetRequiredService<CameraRequests>().Attach(view))
            requests.ResetCamera(false, room);

        CollectionAssert.AreEqual(new[] { "True selected after 0 requests", "False Framed after 1 requests" }, announced);
    }
}
