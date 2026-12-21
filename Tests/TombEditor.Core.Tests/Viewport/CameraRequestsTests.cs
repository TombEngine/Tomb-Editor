using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Viewport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Tests.Viewport;

/// <summary>
/// The camera requests of the program: a request made on the registered service reaches the 3D view that attached itself, the last one to attach, and none reaches a view that
/// detached.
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
        var view = new RecordingView();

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

        CollectionAssert.AreEqual(new[] { "reset True", "sector <2, 3>", "fly True", "preview False" }, view.Requests);
        Assert.IsNull(requests.ViewCamera);
    }

    private sealed class RecordingView : ICameraRequests
    {
        public List<string> Requests { get; } = [];

        public Camera? ViewCamera { get; } = new ArcBallCamera(default, 0.0f, 0.0f, -1.0f, 1.0f, 1024.0f, 100.0f, 100000.0f, 1.0f);

        public void ResetCamera(bool newCamera = false, Room? room = null)
            => Requests.Add($"reset {newCamera}");

        public void MoveCameraToSector(VectorInt2 sector)
            => Requests.Add($"sector <{sector.X}, {sector.Y}>");

        public void ToggleFlyMode(bool flying)
            => Requests.Add($"fly {flying}");

        public void ToggleCameraPreview(bool on, PositionBasedObjectInstance? camera = null)
            => Requests.Add($"preview {on}");
    }
}
