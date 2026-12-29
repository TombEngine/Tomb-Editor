using System;

namespace TombEditor.Viewport;

/// <summary>
/// The state of the 3D view that other parts of the editor read: whether its camera flies, whether it shows the view of a camera of the level, and whether it hides the selected
/// object while a color is picked. One instance serves the whole program: the 3D view outlives a level, and it leaves the fly mode and the preview itself when another level is
/// opened.
/// </summary>
/// <remarks>
/// The 3D view sets the fly mode and the preview as it enters and leaves them; a part of the editor that wants them asks the view through <see cref="ICameraRequests"/>. A change
/// is committed first and then announced on the messenger of the program (<see cref="FlyModeChangedMessage"/>, <see cref="CameraPreviewChangedMessage"/>,
/// <see cref="SelectionHiddenChangedMessage"/>), once per change and never for a value equal to the one before. The values can be read on any thread; the changes are made on
/// the UI thread, and the recipients run on it.
/// </remarks>
public interface IViewportService
{
    /// <summary>Gets a value that tells whether the camera of the 3D view flies, steered by the keys and the mouse; it starts as <see langword="false"/>.</summary>
    bool FlyMode { get; }

    /// <summary>Gets what the camera preview of the 3D view shows; it starts as <see cref="CameraPreviewType.None"/>.</summary>
    CameraPreviewType CameraPreview { get; }

    /// <summary>
    /// Gets a value that tells whether the 3D view hides the outline of the selected object in the lighting mode, so the color that is being picked for it can be judged; it starts
    /// as <see langword="false"/>.
    /// </summary>
    bool SelectionHidden { get; }

    /// <summary>Gets a value that tells whether the user is dragging something in the 3D view right now, so the level is about to change again. It is not announced.</summary>
    bool IsGestureRunning { get; }

    /// <summary>Records that the camera of the 3D view started or stopped flying.</summary>
    /// <param name="flying"><see langword="true"/> when it flies.</param>
    void SetFlyMode(bool flying);

    /// <summary>Records what the camera preview of the 3D view shows.</summary>
    /// <param name="preview">The preview, or <see cref="CameraPreviewType.None"/> when the view shows its own camera.</param>
    void SetCameraPreview(CameraPreviewType preview);

    /// <summary>Hides or shows the outline of the selected object in the lighting mode.</summary>
    /// <param name="hidden"><see langword="true"/> to hide it.</param>
    void HideSelection(bool hidden);

    /// <summary>Takes a view whose gestures <see cref="IsGestureRunning"/> tells of, in place of the one before.</summary>
    /// <param name="isRunning">Tells whether a gesture is running in the view.</param>
    /// <returns>Lets the view go when it is disposed.</returns>
    IDisposable WatchGestures(Func<bool> isRunning);
}
