#nullable enable

using Nickelony.Toolkit.Windowing;
using System;
using System.Windows;
using System.Windows.Threading;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF.Controls.Rendering;
using WadTool.Services;

namespace WadTool.Controls;

/// <summary>Decides what the 3D view of the main window shows: the selected object of a wad, or the state of it that a dialog previews.</summary>
/// <param name="panel">The 3D view.</param>
internal sealed class MainObjectView(PanelItemPreview panel) : IObjectPreview
{
    private Wad2? _wad;
    private IWadObject? _object;
    private Func<IWadObject?>? _create;
    private bool _isPreviewing;
    private CameraWindow? _cameraWindow;

    /// <summary>Shows an object of a wad and fits the camera to it. The camera stays when the object changed while a dialog previews it, so that accepting the dialog does not move the picture.</summary>
    /// <param name="wad">The wad, or <see langword="null"/> when nothing is selected.</param>
    /// <param name="wadObject">The object, or <see langword="null"/> when the wad does not have it.</param>
    public void ShowObject(Wad2? wad, IWadObject? wadObject)
    {
        bool keepsCamera = _isPreviewing && IsSameSlot(wadObject);

        _create = null;
        _wad = wad;
        _object = wadObject;
        panel.CurrentObject = GetShown(wadObject);

        if (wad is not null && !keepsCamera)
            panel.ResetCamera();

        panel.Invalidate();
    }

    /// <inheritdoc />
    public void Show(Func<IWadObject?> create)
    {
        bool isWaiting = _create is not null;

        _isPreviewing = true;
        _create = create;

        if (!isWaiting)
            _ = panel.Dispatcher.BeginInvoke(DispatcherPriority.Background, ShowNewest);
    }

    /// <inheritdoc />
    public void AllowCamera(Window dialog)
    {
        if (_cameraWindow is not null || GetScreenBounds() is null || Window.GetWindow(panel) is not { } main)
            return;

        _cameraWindow = new CameraWindow(panel, GetScreenBounds, main, dialog);
        _cameraWindow.Cover();
    }

    /// <inheritdoc />
    public void End()
    {
        _cameraWindow?.Close();
        _cameraWindow = null;
        _create = null;
        _isPreviewing = false;

        // The view releases the buffers of the last preview when it gets another object.
        panel.CurrentObject = GetShown(_object);
    }

    /// <inheritdoc />
    public WindowBounds? GetScreenBounds()
    {
        if (!panel.IsVisible || PresentationSource.FromVisual(panel) is null)
            return null;

        var start = panel.PointToScreen(new Point(0.0, 0.0));
        var end = panel.PointToScreen(new Point(panel.ActualWidth, panel.ActualHeight));

        return new WindowBounds((int)start.X, (int)start.Y, (int)(end.X - start.X), (int)(end.Y - start.Y));
    }

    private void ShowNewest()
    {
        if (_create is not { } create)
            return;

        _create = null;

        // An agent can select another object while the dialog is open.
        if (create() is { } preview && IsSameSlot(preview))
            panel.CurrentObject = GetShown(preview);
    }

    // Lara and some others have dummy meshes, for which the view shows the meshes of their skin.
    private IWadObject? GetShown(IWadObject? wadObject)
    {
        if (_wad is not { } wad || wadObject is not WadMoveable moveable)
            return wadObject;

        return wad.TryGet(new WadMoveableId(TrCatalog.GetMoveableSkin(wad.GameVersion, moveable.Id.TypeId))) is WadMoveable skin && skin.Id != moveable.Id
            ? moveable.ReplaceDummyMeshes(skin)
            : moveable;
    }

    private bool IsSameSlot(IWadObject? wadObject)
        => wadObject is not null && wadObject.Id.Equals(_object?.Id);
}
