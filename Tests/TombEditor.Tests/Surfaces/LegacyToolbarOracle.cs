using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombEditor.Commands;
using TombEditor.Features.Toolbar;
using TombLib.LevelData;
using static TombLib.LevelData.TRVersion;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The rules of the toolbar as the program had them before the surfaces moved to the command host: a frozen copy of <c>ToolbarEnableRules</c> and of the toggle bindings of <c>EditorToolButton</c> (the
/// configuration flag, the editor mode, the selected portal), and of the check marks of the dropdown that draws objects. The parity tests compare the real toolbar with it.
/// </summary>
/// <remarks>
/// <para>
/// Nothing here may be changed to follow the program. The copy differs from the original in what is not a rule: the buttons are built here from the specs of the registry, the original
/// read <c>Editor.Instance</c> where this class has its editor, the clipboard is a seam, and the icon that the undo button shows is kept as a key, where the original set the image.
/// </para>
/// </remarks>
internal sealed class LegacyToolbarOracle : IDisposable
{
    private readonly Editor _editor;
    private readonly IClipboardQuery _clipboard;
    private readonly List<Action> _clipboardListeners = [];
    private readonly Dictionary<string, MenuItem> _drawObjectItems = [];

    public LegacyToolbarOracle(Editor editor, IClipboardQuery clipboard)
    {
        _editor = editor;
        _clipboard = clipboard;

        foreach (ToolbarButtonSpec spec in ToolbarButtonRegistry.Specs)
        {
            if (spec.Kind == ToolbarButtonKind.DrawObjectsMenu)
                continue;

            ButtonBase button = spec.Kind == ToolbarButtonKind.Toggle ? new ToggleButton() : new Button();

            Buttons[spec.Token] = button;
            AttachRule(button, spec.Command);

            if (spec.ActiveMode is { } mode)
                AttachMode(button, mode);

            if (spec.ConfigFlag is { } flag)
                AttachConfigFlag(button, flag);

            if (spec.PortalOpacity is { } opacity)
                AttachPortalOpacity(button, opacity);

            if (spec.PortalEffect is { } effect)
                AttachPortalEffect(button, effect);
        }

        foreach (var (command, _) in ToolbarButtonRegistry.DrawObjectsItems)
            _drawObjectItems[command] = new MenuItem();
    }

    /// <summary>Gets the buttons by the token of their spec.</summary>
    public Dictionary<string, ButtonBase> Buttons { get; } = [];

    /// <summary>Gets the key of the icon that the undo button shows.</summary>
    public string UndoIconKey { get; private set; } = "General/undo";

    /// <summary>Gets the item that the dropdown that draws objects holds for a command.</summary>
    public MenuItem DrawObjectsItem(string command)
        => _drawObjectItems[command];

    public void Dispose()
    {
        foreach (Action detach in _detach)
            detach();

        _detach.Clear();
    }

    /// <summary>The clipboard changed.</summary>
    public void NotifyClipboardChanged()
    {
        foreach (Action listener in _clipboardListeners)
            listener();
    }

    /// <summary>The dropdown that draws objects opened (DrawObjectsMenu_Opened).</summary>
    public void OpenDrawObjectsMenu()
    {
        foreach (var (command, flagName) in ToolbarButtonRegistry.DrawObjectsItems)
        {
            MenuItem item = _drawObjectItems[command];
            PropertyInfo? prop = typeof(Configuration).GetProperty(flagName);

            if (prop is null || prop.PropertyType != typeof(bool))
                continue;

            item.IsCheckable = true;
            item.IsChecked = prop.GetValue(_editor.Configuration) is true;

            // Volumes only exist in TombEngine levels.
            if (flagName == "Rendering3D_ShowVolumes")
                item.IsEnabled = _editor.Level?.IsTombEngine ?? false;
        }
    }

    private readonly List<Action> _detach = [];

    private void Subscribe(Action<IEditorEvent> handler)
    {
        _editor.EditorEventRaised += handler;
        _detach.Add(() => _editor.EditorEventRaised -= handler);
    }

    // ----- ToolbarEnableRules -----

    private static bool HasRule(string command) => command is "Undo" or "Redo" or "Copy" or "StampObject" or "Paste"
        or "ResetCamera" or "ToggleFlipMap" or "AddBoxVolume" or "AddSphereVolume" or "AddSprite";

    private void AttachRule(ButtonBase button, string command)
    {
        if (!HasRule(command))
            return;

        Apply(button, command, null);
        Subscribe(editorEvent => Apply(button, command, editorEvent));

        if (command == "Paste")
            _clipboardListeners.Add(() => Apply(button, command, null));
    }

    private void Apply(ButtonBase button, string command, IEditorEvent? editorEvent)
    {
        var editor = _editor;

        switch (command)
        {
            case "Undo" when editorEvent is Editor.UndoStackChangedEvent undo:
                button.IsEnabled = undo.UndoPossible;
                UndoIconKey = undo.UndoPossible && !undo.UndoReversible ? "General/undo_irreversible" : "General/undo";
                break;

            case "Redo" when editorEvent is Editor.UndoStackChangedEvent redo:
                button.IsEnabled = redo.RedoPossible;
                break;

            case "Undo" or "Redo":
                // The undo stack is empty until the first change.
                if (editorEvent is null)
                    button.IsEnabled = false;
                break;

            case "Copy" or "StampObject":
                button.IsEnabled = editor.SelectedObject is ISpatial;
                break;

            case "Paste":
                button.IsEnabled = editor.Mode != EditorMode.Map2D && _clipboard.CanPaste(roomMode: false, includeSectors: false);
                break;

            case "ResetCamera":
                button.IsEnabled = editor.Mode != EditorMode.Map2D;
                break;

            case "ToggleFlipMap":
                button.IsEnabled = editor.SelectedRoom?.Alternated ?? false;
                if (button is ToggleButton flipMap)
                    flipMap.IsChecked = editor.SelectedRoom?.AlternateBaseRoom is not null;
                break;

            case "AddBoxVolume" or "AddSphereVolume":
                button.IsEnabled = editor.Level?.IsTombEngine ?? false;
                break;

            case "AddSprite":
                button.IsEnabled = editor.Level is { } level && level.Settings.GameVersion.Native() <= Game.TR2;
                break;
        }
    }

    // ----- EditorToolButton -----

    private void AttachConfigFlag(ButtonBase button, string flagName)
    {
        if (button is not ToggleButton toggle)
            return;

        var prop = typeof(Configuration).GetProperty(flagName, BindingFlags.Public | BindingFlags.Instance);

        if (prop is null || prop.PropertyType != typeof(bool))
            return;

        ApplyConfigFlag(toggle, prop);
        Subscribe(ev =>
        {
            if (ev is Editor.ConfigurationChangedEvent or Editor.InitEvent)
                ApplyConfigFlag(toggle, prop);
        });
    }

    private void ApplyConfigFlag(ToggleButton toggle, PropertyInfo prop)
    {
        var value = prop.GetValue(_editor.Configuration) is true;

        if (toggle.IsChecked != value)
            toggle.IsChecked = value;
    }

    private void AttachMode(ButtonBase button, EditorMode mode)
    {
        if (button is not ToggleButton toggle)
            return;

        ApplyMode(toggle, mode);
        Subscribe(ev =>
        {
            if (ev is Editor.ModeChangedEvent or Editor.InitEvent)
                ApplyMode(toggle, mode);
        });
    }

    private void ApplyMode(ToggleButton toggle, EditorMode mode)
    {
        var active = _editor.Mode == mode;

        if (toggle.IsChecked != active)
            toggle.IsChecked = active;
    }

    private void AttachPortalOpacity(ButtonBase button, PortalOpacity opacity)
    {
        if (button is not ToggleButton toggle)
            return;

        ApplyPortalOpacity(toggle, opacity);
        Subscribe(ev =>
        {
            if (ev is Editor.SelectedObjectChangedEvent or Editor.ObjectChangedEvent or Editor.InitEvent)
                ApplyPortalOpacity(toggle, opacity);
        });
    }

    private void ApplyPortalOpacity(ToggleButton toggle, PortalOpacity opacity)
    {
        var portal = _editor.SelectedObject as PortalInstance;

        toggle.IsEnabled = portal is not null;

        var active = portal is not null && portal.Opacity == opacity;

        if (toggle.IsChecked != active)
            toggle.IsChecked = active;
    }

    private void AttachPortalEffect(ButtonBase button, PortalEffectType effect)
    {
        if (button is not ToggleButton toggle)
            return;

        ApplyPortalEffect(toggle, effect);
        Subscribe(ev =>
        {
            if (ev is Editor.SelectedObjectChangedEvent or Editor.ObjectChangedEvent or Editor.InitEvent
                or Editor.LevelChangedEvent or Editor.GameVersionChangedEvent)
                ApplyPortalEffect(toggle, effect);
        });
    }

    private void ApplyPortalEffect(ToggleButton toggle, PortalEffectType effect)
    {
        var portal = _editor.SelectedObject as PortalInstance;

        toggle.IsEnabled = portal is not null && (_editor.Level?.IsTombEngine ?? false);

        var active = portal is not null && portal.Effect == effect;

        if (toggle.IsChecked != active)
            toggle.IsChecked = active;
    }
}
