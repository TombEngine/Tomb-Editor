using System.Collections.Generic;
using TombEditor.FlybyCameras;
using TombEditor.Navigation;
using TombEditor.Viewport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TestSupport;

/// <summary>
/// A 3D view that the camera requests of the editor reach in tests: it records each request as a short line, and has a camera of its own.
/// </summary>
internal sealed class RecordingCameraView : ICameraRequests
{
    /// <summary>Gets the requests so far, in the order they arrived, such as <c>reset True</c> or <c>sector 1 2</c>.</summary>
    public List<string> Requests { get; } = [];

    /// <inheritdoc/>
    public Camera? ViewCamera { get; } = new ArcBallCamera(default, 0.0f, 0.0f, -1.0f, 1.0f, 1024.0f, 100.0f, 100000.0f, 1.0f);

    /// <inheritdoc/>
    public void ResetCamera(bool newCamera = false, Room? room = null)
        => Requests.Add($"reset {newCamera}");

    /// <inheritdoc/>
    public void MoveCameraToSector(VectorInt2 sector)
        => Requests.Add($"sector {sector.X} {sector.Y}");

    /// <summary>Gets what the view was last asked to look at, or <see langword="null"/> for nothing yet.</summary>
    public ViewFocus? Focus { get; private set; }

    /// <inheritdoc/>
    public void FocusCamera(ViewFocus focus)
    {
        Focus = focus;
        Requests.Add("focus");
    }

    /// <inheritdoc/>
    public void ToggleFlyMode(bool flying)
        => Requests.Add($"fly {flying}");

    /// <inheritdoc/>
    public void ToggleCameraPreview(bool on, PositionBasedObjectInstance? camera = null)
        => Requests.Add($"preview {on}");

    /// <inheritdoc/>
    public void ShowPreviewFrame(FlybyCameraInstance camera)
        => Requests.Add("preview of a flyby camera");

    /// <inheritdoc/>
    public void ShowPreviewFrame(FlybyFrameState frame)
        => Requests.Add($"preview frame {frame.Fov}");
}
