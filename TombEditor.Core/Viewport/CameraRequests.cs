using CommunityToolkit.Mvvm.Messaging;
using System;
using TombEditor.FlybyCameras;
using TombEditor.Navigation;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Viewport;

/// <summary>
/// The camera requests of the program (one instance): they reach the 3D view that is attached, the last one to attach, and do nothing while none is. A reset of the camera
/// (<see cref="CameraResetMessage"/>) and the start or the end of a flight (<see cref="FlyModeToggledMessage"/>) or of a preview (<see cref="CameraPreviewToggledMessage"/>) are
/// announced after the view did it, whether a view is attached or not.
/// </summary>
/// <param name="messenger">The messenger of the program, on which the requests that others follow are announced.</param>
public sealed class CameraRequests(IMessenger messenger) : ICameraRequests
{
    private readonly RequestTarget<ICameraRequests> _view = new();

    /// <summary>Makes a 3D view the one that carries out the requests, in place of the one attached before.</summary>
    /// <param name="view">The view.</param>
    /// <returns>An attachment whose disposal detaches the view, unless another view attached since.</returns>
    public IDisposable Attach(ICameraRequests view)
        => _view.Attach(view);

    /// <inheritdoc/>
    public Camera? ViewCamera => _view.Current?.ViewCamera;

    /// <inheritdoc/>
    public void ResetCamera(bool newCamera = false, Room? room = null)
    {
        _view.Current?.ResetCamera(newCamera, room);
        messenger.Send(new CameraResetMessage(newCamera, room));
    }

    /// <inheritdoc/>
    public void MoveCameraToSector(VectorInt2 sector)
        => _view.Current?.MoveCameraToSector(sector);

    /// <inheritdoc/>
    public void FocusCamera(ViewFocus focus)
        => _view.Current?.FocusCamera(focus);

    /// <inheritdoc/>
    public void ToggleFlyMode(bool flying)
    {
        _view.Current?.ToggleFlyMode(flying);
        messenger.Send(new FlyModeToggledMessage(flying));
    }

    /// <inheritdoc/>
    public void ToggleCameraPreview(bool on, PositionBasedObjectInstance? camera = null)
    {
        _view.Current?.ToggleCameraPreview(on, camera);
        messenger.Send(new CameraPreviewToggledMessage(on, camera));
    }

    /// <inheritdoc/>
    public void ShowPreviewFrame(FlybyCameraInstance camera)
        => _view.Current?.ShowPreviewFrame(camera);

    /// <inheritdoc/>
    public void ShowPreviewFrame(FlybyFrameState frame)
        => _view.Current?.ShowPreviewFrame(frame);
}
