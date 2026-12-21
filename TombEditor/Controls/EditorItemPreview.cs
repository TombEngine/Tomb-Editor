#nullable enable

using DragDropEffects = TombLib.Input.TransferEffects;
using MouseButtons = TombLib.Input.PointerButtons;
using MouseEventArgs = TombLib.Input.PointerEventArgs;
using System;
using System.Numerics;
using TombEditor.Settings;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Controls;

/// <summary>Renders browser and WAD previews using the editor's current settings.</summary>
public sealed class EditorItemPreview : PanelItemPreview
{
    private readonly Editor _editor;
    private readonly bool _allowDragging;

    // The settings that each frame reads, read again at each change of the configuration.
    private bool _antialias;
    private Vector4 _clearColor;

    public EditorItemPreview(Editor editor, bool allowDragging = true)
    {
        _editor = editor;
        _allowDragging = allowDragging;
        ReadFrameSettings();
        _editor.EditorEventRaised += OnEditorEvent;
    }

    private void ReadFrameSettings()
    {
        _antialias = _editor.Settings.Get(ItemPreviewSettings.Antialias);
        _clearColor = ViewColorScheme.Get(_editor.Settings, ThemeSettings.Background3D);
    }

    private void OnEditorEvent(IEditorEvent editorEvent)
    {
        if (editorEvent is Editor.ConfigurationChangedEvent)
        {
            ReadFrameSettings();
            Camera.FieldOfView = _editor.Settings.Get(ItemPreviewSettings.FieldOfView) * (float)(Math.PI / 180);
        }

        if (editorEvent is Editor.ChosenItemsChangedEvent)
            ResetCamera();

        if (editorEvent is Editor.LoadedWadsChangedEvent or Editor.LoadedImportedGeometriesChangedEvent or Editor.LevelChangedEvent)
            GarbageCollect();

        if (editorEvent is Editor.ConfigurationChangedEvent or Editor.ChosenItemsChangedEvent or Editor.LoadedWadsChangedEvent
            or Editor.LoadedImportedGeometriesChangedEvent or Editor.LevelChangedEvent or Editor.EditorFocusedEvent)
        {
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (_allowDragging && e.Button == MouseButtons.Left && CurrentObject is not null)
            DoDragDrop(CurrentObject, DragDropEffects.Copy);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _editor.EditorEventRaised -= OnEditorEvent;

        base.Dispose(disposing);
    }

    protected override bool Antialias => _antialias;

    protected override Vector4 ClearColor => _clearColor;
    public override float FieldOfView => _editor.Settings.Get(ItemPreviewSettings.FieldOfView);
    public override float NavigationSpeedMouseWheelZoom => _editor.Settings.Get(ItemPreviewSettings.NavigationSpeedMouseWheelZoom);
    public override float NavigationSpeedMouseZoom => _editor.Settings.Get(ItemPreviewSettings.NavigationSpeedMouseZoom);
    public override float NavigationSpeedMouseTranslate => _editor.Settings.Get(ItemPreviewSettings.NavigationSpeedMouseTranslate);
    public override float NavigationSpeedMouseRotate => _editor.Settings.Get(ItemPreviewSettings.NavigationSpeedMouseRotate);
    public override bool ReadOnly => true;
}
