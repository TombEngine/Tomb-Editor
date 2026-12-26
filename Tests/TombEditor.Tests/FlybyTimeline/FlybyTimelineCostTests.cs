using System.Numerics;
using TestSupport;
using TombEditor.Features.FlybyTimeline.Preview;
using TombEditor.Features.FlybyTimeline.ViewModel;
using TombEditor.FlybyCameras;
using TombEditor.Navigation;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombEditor.Viewport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Tests.FlybyTimeline;

/// <summary>What the flyby timeline takes for one frame while it plays a sequence.</summary>
[TestClass]
[DoNotParallelize]
public sealed class FlybyTimelineCostTests
{
    private const int Frames = 60;

    // The text of the time takes 40 bytes; the rest depends on what ran in the process before.
    private const long Ceiling = 112;

    [TestMethod]
    public void AFrameOfAFlybyTakesFewBytes_AndMovesThePlayheadOnce() => StaUiThread.Run(static () =>
    {
        using var services = new DialogServiceScope();
        using Editor editor = UndoTestSupport.CreateEditor();
        var view = new PreviewingView(editor.Service<IViewportService>());
        using IDisposable attachment = editor.Service<CameraRequests>().Attach(view);

        // A flyby that is slow enough to last for the whole test.
        FlybyTestFactory.CreateLinearSequence(editor.SelectedRoom, 0, new Vector3(1024.0f), new Vector3(400000.0f, 1024.0f, 1024.0f), new Vector3(800000.0f, 1024.0f, 1024.0f));

        var preview = editor.MakePanel<FlybyPreviewController>();
        FlybyTimelineViewModel timeline = editor.MakeFlybyTimeline(preview);
        int moves = 0;
        long smallest = long.MaxValue;

        timeline.TogglePlayStopCommand.Execute(null);
        timeline.PropertyChanged += (_, e) => moves += e.PropertyName == nameof(FlybyTimelineViewModel.PlayheadSeconds) ? 1 : 0;
        Assert.IsTrue(timeline.IsPlaying);

        // The first rounds also pay for what the runtime compiles.
        for (int round = 0; round < 6; round++)
        {
            moves = 0;
            view.Frames = 0;

            long before = GC.GetAllocatedBytesForCurrentThread();

            for (int frame = 0; frame < Frames; frame++)
            {
                Thread.Sleep(2);
                preview.OnPlaybackTick();
            }

            smallest = Math.Min(smallest, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.IsTrue(timeline.IsPlaying);
        Assert.AreEqual(Frames, view.Frames);
        Assert.AreEqual(Frames, moves);
        timeline.Cleanup();
        Assert.AreEqual(CameraPreviewType.None, editor.CameraPreviewMode);

        Console.WriteLine($"COST flyby frame: {smallest / Frames} bytes");
        Assert.IsTrue(smallest / Frames <= Ceiling, $"A frame takes {smallest / Frames} bytes, and the ceiling is {Ceiling}.");
    });

    // A 3D view that shows whatever the timeline feeds.
    private sealed class PreviewingView(IViewportService viewport) : ICameraRequests
    {
        public int Frames { get; set; }

        public Camera? ViewCamera { get; } = new ArcBallCamera(default, 0.0f, 0.0f, -1.0f, 1.0f, 1024.0f, 100.0f, 100000.0f, 1.0f);

        public void ToggleCameraPreview(bool on, PositionBasedObjectInstance? camera = null)
            => viewport.SetCameraPreview(on ? CameraPreviewType.Static : CameraPreviewType.None);

        public void ShowPreviewFrame(FlybyFrameState frame)
            => Frames++;

        public void ShowPreviewFrame(FlybyCameraInstance camera)
        { }

        public void ResetCamera(bool newCamera = false, Room? room = null)
        { }

        public void MoveCameraToSector(VectorInt2 sector)
        { }

        public void FocusCamera(ViewFocus focus)
        { }

        public void ToggleFlyMode(bool flying)
        { }
    }
}
