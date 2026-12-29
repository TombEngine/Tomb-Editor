using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Threading;

namespace TombEditor.Viewport;

/// <summary>
/// The state of the 3D view, kept as one immutable state that a change replaces, so a reader on another thread always sees values that belong together.
/// </summary>
/// <param name="messenger">The messenger of the program, on which the changes are announced.</param>
public sealed class ViewportService(IMessenger messenger) : IViewportService
{
    private State _state = new(false, CameraPreviewType.None, false);
    private readonly RequestTarget<Func<bool>> _gestures = new();

    /// <inheritdoc/>
    public bool FlyMode => Volatile.Read(ref _state).FlyMode;

    /// <inheritdoc/>
    public CameraPreviewType CameraPreview => Volatile.Read(ref _state).CameraPreview;

    /// <inheritdoc/>
    public bool SelectionHidden => Volatile.Read(ref _state).SelectionHidden;

    /// <inheritdoc/>
    public bool IsGestureRunning => _gestures.Current?.Invoke() == true;

    /// <inheritdoc/>
    public void SetFlyMode(bool flying)
    {
        State previous = _state;

        if (flying == previous.FlyMode)
            return;

        Volatile.Write(ref _state, previous with { FlyMode = flying });
        messenger.Send(new FlyModeChangedMessage(previous.FlyMode, flying));
    }

    /// <inheritdoc/>
    public void SetCameraPreview(CameraPreviewType preview)
    {
        State previous = _state;

        if (preview == previous.CameraPreview)
            return;

        Volatile.Write(ref _state, previous with { CameraPreview = preview });
        messenger.Send(new CameraPreviewChangedMessage(previous.CameraPreview, preview));
    }

    /// <inheritdoc/>
    public void HideSelection(bool hidden)
    {
        State previous = _state;

        if (hidden == previous.SelectionHidden)
            return;

        Volatile.Write(ref _state, previous with { SelectionHidden = hidden });
        messenger.Send(new SelectionHiddenChangedMessage(previous.SelectionHidden, hidden));
    }

    /// <inheritdoc/>
    public IDisposable WatchGestures(Func<bool> isRunning)
        => _gestures.Attach(isRunning);

    private sealed record State(bool FlyMode, CameraPreviewType CameraPreview, bool SelectionHidden);
}
