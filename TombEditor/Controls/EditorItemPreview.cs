#nullable enable

using DragDropEffects = TombLib.Input.TransferEffects;
using MouseButtons = TombLib.Input.PointerButtons;
using MouseEventArgs = TombLib.Input.PointerEventArgs;
using System;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Settings;
using TombEditor.Shell;
using TombLib.Workbench.Settings;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Controls;

/// <summary>Renders browser and WAD previews using the editor's current settings.</summary>
internal sealed class EditorItemPreview : PanelItemPreview
{
    private readonly ViewMessages _messages;
    private readonly ISettings _settings;
    private readonly bool _allowDragging;

    // The settings that each frame reads, read again at each change of the configuration.
    private bool _antialias;
    private Vector4 _clearColor;

    /// <summary>Initializes a new instance of the <see cref="EditorItemPreview"/> class, which follows the settings and the resources of the open level until it is disposed.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="settings">The settings of the editor.</param>
    /// <param name="allowDragging">Whether the user can drag the shown object into the level.</param>
    public EditorItemPreview(ViewMessages messages, ISettings settings, bool allowDragging = true)
    {
        _messages = messages;
        _settings = settings;
        _allowDragging = allowDragging;
        ReadFrameSettings();

        messages.For(this)
            .On<SettingsAppliedMessage>(static (preview, _) => preview.OnSettingsApplied())
            .On<LoadedWadsChangedMessage>(static (preview, _) => preview.OnResourcesChanged())
            .On<LoadedImportedGeometriesChangedMessage>(static (preview, _) => preview.OnResourcesChanged())
            .On<LevelOpenedMessage>(static (preview, _) => preview.OnResourcesChanged())
            .On<ShellActivatedMessage>(static (preview, _) => preview.Invalidate());
    }

    private void ReadFrameSettings()
    {
        _antialias = _settings.Get(ItemPreviewSettings.Antialias);
        _clearColor = ViewColorScheme.Get(_settings, ThemeSettings.Background3D);
    }

    private void OnSettingsApplied()
    {
        ReadFrameSettings();
        Camera.FieldOfView = _settings.Get(ItemPreviewSettings.FieldOfView) * (float)(Math.PI / 180);
        Invalidate();
    }

    private void OnResourcesChanged()
    {
        GarbageCollect();
        Invalidate();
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
            _messages.Stop(this);

        base.Dispose(disposing);
    }

    protected override bool Antialias => _antialias;

    protected override Vector4 ClearColor => _clearColor;
    public override float FieldOfView => _settings.Get(ItemPreviewSettings.FieldOfView);
    public override float NavigationSpeedMouseWheelZoom => _settings.Get(ItemPreviewSettings.NavigationSpeedMouseWheelZoom);
    public override float NavigationSpeedMouseZoom => _settings.Get(ItemPreviewSettings.NavigationSpeedMouseZoom);
    public override float NavigationSpeedMouseTranslate => _settings.Get(ItemPreviewSettings.NavigationSpeedMouseTranslate);
    public override float NavigationSpeedMouseRotate => _settings.Get(ItemPreviewSettings.NavigationSpeedMouseRotate);
    public override bool ReadOnly => true;
}
