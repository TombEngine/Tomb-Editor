using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Features.Toolbar;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Undo;
using TombLib.LevelData;
using TombLib.Workbench.Settings;
using static TombLib.LevelData.TRVersion;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The rules of the toolbar as the program had them before the surfaces moved to the command host: a frozen copy of <c>ToolbarEnableRules</c> and of the toggle bindings of <c>EditorToolButton</c> (the
/// configuration flag, the editor mode, the selected portal), and of the check marks of the dropdown that draws objects. The parity tests compare the real toolbar with it.
/// </summary>
/// <remarks>
/// <para>
/// Nothing here may be changed to follow the program. The copy differs from the original in what is not a rule: the buttons are built here from the specs of the registry, the original
/// heard the events of the old editor class where this class hears the messages that stand for them, the clipboard is a seam, and the icon that the undo button shows is kept as a key,
/// where the original set the image.
/// </para>
/// </remarks>
internal sealed class LegacyToolbarOracle : IDisposable
{
    private readonly Workspace _workspace;
    private readonly IClipboardQuery _clipboard;
    private readonly List<Action> _clipboardListeners = [];
    private readonly Dictionary<string, MenuItem> _menuItems = [];

    public LegacyToolbarOracle(Workspace workspace, IClipboardQuery clipboard)
    {
        _workspace = workspace;
        _clipboard = clipboard;

        foreach (ToolbarButtonSpec spec in ToolbarButtonRegistry.Specs)
        {
            if (spec.Menu is { } menu)
            {
                foreach ((string command, _) in menu.Items)
                    _menuItems[command] = new MenuItem();

                continue;
            }

            ButtonBase button = spec.Kind == ToolbarButtonKind.Toggle ? new ToggleButton() : new Button();

            Buttons[spec.Token] = button;
            AttachRule(button, spec.Command);

            if (spec.ActiveMode is { } mode)
                AttachMode(button, mode);

            if (spec.Flag is { } flag)
                AttachConfigFlag(button, flag);

            if (spec.PortalOpacity is { } opacity)
                AttachPortalOpacity(button, opacity);

            if (spec.PortalEffect is { } effect)
                AttachPortalEffect(button, effect);
        }
    }

    /// <summary>Gets the buttons by the token of their spec.</summary>
    public Dictionary<string, ButtonBase> Buttons { get; } = [];

    /// <summary>Gets the key of the icon that the undo button shows.</summary>
    public string UndoIconKey { get; private set; } = "General/undo";

    /// <summary>Gets the item that a dropdown holds for a command. The one that draws objects came with the old program, the others follow its rules.</summary>
    public MenuItem MenuItem(string command)
        => _menuItems[command];

    public void Dispose()
    {
        foreach (IDisposable listener in _detach)
            listener.Dispose();

        _detach.Clear();
    }

    /// <summary>The clipboard changed.</summary>
    public void NotifyClipboardChanged()
    {
        foreach (Action listener in _clipboardListeners)
            listener();
    }

    /// <summary>A dropdown opened (DrawObjectsMenu_Opened).</summary>
    public void OpenMenu(ToolbarMenuSpec menu)
    {
        foreach ((string command, SettingDescriptor<bool> flag) in menu.Items)
        {
            MenuItem item = _menuItems[command];

            item.IsCheckable = true;
            item.IsChecked = _workspace.Settings.Get(flag);

            // Volumes only exist in TombEngine levels.
            if (flag == ViewportSettings.ShowVolumes)
                item.IsEnabled = _workspace.Level?.IsTombEngine ?? false;

            if (flag == ViewportSettings.ShowFogBulbs)
                item.IsEnabled = _workspace.Level is { } fogLevel && fogLevel.Settings.GameVersion.Native() >= Game.TR4;

            if (flag == ViewportSettings.ShowDistanceFog)
                item.IsEnabled = _workspace.Level is { } farLevel && farLevel.Settings.GameVersion != Game.TR5;
        }
    }

    private readonly List<IDisposable> _detach = [];

    private void Subscribe(Action<object> handler)
        => _detach.Add(_workspace.Hear(handler));

    // ----- ToolbarEnableRules -----

    private static bool HasRule(string command) => command is "Undo" or "Redo" or "Copy" or "StampObject" or "Paste"
        or "ResetCamera" or "ToggleFlipMap" or "AddBoxVolume" or "AddSphereVolume" or "AddSprite" or "ShowFogBulbs" or "ShowDistanceFog";

    private void AttachRule(ButtonBase button, string command)
    {
        if (!HasRule(command))
            return;

        Apply(button, command, null);
        Subscribe(editorEvent => Apply(button, command, editorEvent));

        if (command == "Paste")
            _clipboardListeners.Add(() => Apply(button, command, null));
    }

    private void Apply(ButtonBase button, string command, object? editorEvent)
    {
        var workspace = _workspace;

        switch (command)
        {
            case "Undo" when editorEvent is UndoStackChangedMessage undo:
                button.IsEnabled = undo.UndoPossible;
                UndoIconKey = undo.UndoPossible && !undo.UndoReversible ? "General/undo_irreversible" : "General/undo";
                break;

            case "Redo" when editorEvent is UndoStackChangedMessage redo:
                button.IsEnabled = redo.RedoPossible;
                break;

            case "Undo" or "Redo":
                // The undo stack is empty until the first change.
                if (editorEvent is null)
                    button.IsEnabled = false;
                break;

            case "Copy" or "StampObject":
                button.IsEnabled = workspace.Selection.Object is ISpatial;
                break;

            case "Paste":
                button.IsEnabled = workspace.Modes.Mode != EditorMode.Map2D && _clipboard.CanPaste(roomMode: false, includeSectors: false);
                break;

            case "ResetCamera":
                button.IsEnabled = workspace.Modes.Mode != EditorMode.Map2D;
                break;

            case "ToggleFlipMap":
                button.IsEnabled = workspace.Selection.Room?.Alternated ?? false;
                if (button is ToggleButton flipMap)
                    flipMap.IsChecked = workspace.Selection.Room?.AlternateBaseRoom is not null;
                break;

            case "AddBoxVolume" or "AddSphereVolume":
                button.IsEnabled = workspace.Level?.IsTombEngine ?? false;
                break;

            case "AddSprite":
                button.IsEnabled = workspace.Level is { } level && level.Settings.GameVersion.Native() <= Game.TR2;
                break;

            // The switches of the fog came after the old program.
            case "ShowFogBulbs":
                button.IsEnabled = workspace.Level is { } fogLevel && fogLevel.Settings.GameVersion.Native() >= Game.TR4;
                break;

            case "ShowDistanceFog":
                button.IsEnabled = workspace.Level is { } farLevel && farLevel.Settings.GameVersion != Game.TR5;
                break;
        }
    }

    // ----- EditorToolButton -----

    private void AttachConfigFlag(ButtonBase button, SettingDescriptor<bool> flag)
    {
        if (button is not ToggleButton toggle)
            return;

        ApplyConfigFlag(toggle, flag);
        Subscribe(ev =>
        {
            if (ev is SettingsAppliedMessage)
                ApplyConfigFlag(toggle, flag);
        });
    }

    private void ApplyConfigFlag(ToggleButton toggle, SettingDescriptor<bool> flag)
    {
        var value = _workspace.Settings.Get(flag);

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
            if (ev is ModeChangedMessage)
                ApplyMode(toggle, mode);
        });
    }

    private void ApplyMode(ToggleButton toggle, EditorMode mode)
    {
        var active = _workspace.Modes.Mode == mode;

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
            if (ev is ObjectSelectionChangedMessage or ObjectChangedMessage)
                ApplyPortalOpacity(toggle, opacity);
        });
    }

    private void ApplyPortalOpacity(ToggleButton toggle, PortalOpacity opacity)
    {
        var portal = _workspace.Selection.Object as PortalInstance;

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
            if (ev is ObjectSelectionChangedMessage or ObjectChangedMessage
                or LevelOpenedMessage or GameVersionChangedMessage)
                ApplyPortalEffect(toggle, effect);
        });
    }

    private void ApplyPortalEffect(ToggleButton toggle, PortalEffectType effect)
    {
        var portal = _workspace.Selection.Object as PortalInstance;

        toggle.IsEnabled = portal is not null && (_workspace.Level?.IsTombEngine ?? false);

        var active = portal is not null && portal.Effect == effect;

        if (toggle.IsChecked != active)
            toggle.IsChecked = active;
    }
}
