using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.FlybyCameras;
using TombEditor.Navigation;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Viewport;

/// <summary>
/// The camera requests of the program: a request made on the registered service reaches the 3D view that attached itself, the last one to attach, and none reaches a view that
/// detached; a reset, a flight and a preview of the camera are announced after the view did them.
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
            requests.FocusCamera(new ViewFocus(Vector3.One, 5.0f));
            requests.ShowPreviewFrame(new FlybyCameraInstance());
            requests.ShowPreviewFrame(new FlybyFrameState { Fov = 1.0f });

            Assert.AreSame(view.ViewCamera, requests.ViewCamera);
        }

        requests.ToggleFlyMode(false);

        CollectionAssert.AreEqual(new[] { "reset True", "sector 2 3", "fly True", "preview False", "focus", "preview of a flyby camera", "preview frame 1" }, view.Requests);
        Assert.AreEqual(new ViewFocus(Vector3.One, 5.0f), view.Focus);
        Assert.IsNull(requests.ViewCamera);
    }

    [TestMethod]
    public void AResetAFlightAndAPreviewAreAnnouncedAfterTheViewDidThem_AndAlsoWithoutAView()
    {
        using ServiceProvider services = new ServiceCollection().AddTombEditorMessenger().AddTombEditorViewport()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        var requests = services.GetRequiredService<ICameraRequests>();
        var view = new RecordingCameraView();
        var announced = new List<string>();
        var room = new Room(Level.CreateSimpleLevel(), 4, 4, Vector3.One, "Framed");
        var flyby = new FlybyCameraInstance();
        var messenger = services.GetRequiredService<IMessenger>();

        messenger.Register<List<string>, CameraResetMessage>(announced, (log, message) =>
            log.Add($"reset {message.NewCamera} {message.Room?.Name ?? "selected"} after {view.Requests.Count} requests"));
        messenger.Register<List<string>, CameraPreviewToggledMessage>(announced, (log, message) =>
            log.Add($"preview {message.On} {(message.Camera == flyby ? "flyby" : "none")} after {view.Requests.Count} requests"));
        messenger.Register<List<string>, FlyModeToggledMessage>(announced, (log, message) => log.Add($"fly {message.On} after {view.Requests.Count} requests"));

        requests.ResetCamera(true);
        requests.ToggleCameraPreview(false);
        requests.ToggleFlyMode(false);

        using (services.GetRequiredService<CameraRequests>().Attach(view))
        {
            requests.ResetCamera(false, room);
            requests.ToggleCameraPreview(true, flyby);
            requests.ToggleFlyMode(true);
        }

        CollectionAssert.AreEqual(
            new[]
            {
                "reset True selected after 0 requests", "preview False none after 0 requests", "fly False after 0 requests", "reset False Framed after 1 requests",
                "preview True flyby after 2 requests", "fly True after 3 requests"
            },
            announced);
    }
}
