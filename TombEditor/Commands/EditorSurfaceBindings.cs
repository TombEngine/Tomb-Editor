#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using TombEditor.ExtensionHosting;
using TombLib.Icons;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;

namespace TombEditor.Commands;

/// <summary>
/// Binds the menu items, the toolbar buttons and the separators of the main window to the commands of the host: the command that an item runs, its header or tool tip, its shortcut, whether it is
/// enabled, shown and checked, each following the state notices of its command id.
/// </summary>
/// <remarks>
/// <para>
/// <c>EditorMenu</c> and <c>EditorToolButton</c> are the attached properties that a view uses; they call this class, which the container creates once. An item whose command the host does not know shows
/// the id as its header and is never enabled, so a typo is visible; the tests of the views list every id that the XAML and the code name.
/// </para>
/// <para>
/// A checkable item is checked from the rule of its command, and the rule is applied again after every click: a toggle that is clicked flips by itself before the command runs, and a command that
/// changes nothing (the mode that is already active) would leave the item with the wrong mark, because no message tells it otherwise.
/// </para>
/// </remarks>
public sealed class EditorSurfaceBindings
{
    private readonly CommandHost _host;
    private readonly InteractiveCommandStates _states;
    private readonly ShortcutTexts _shortcuts;
    private readonly Dictionary<(string CommandId, CommandSurface Surface), SurfaceCommand> _commands = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="EditorSurfaceBindings"/> class.
    /// </summary>
    /// <param name="host">The host that runs the commands.</param>
    /// <param name="states">The rules of the surfaces.</param>
    /// <param name="shortcuts">The shortcut texts that the items show.</param>
    public EditorSurfaceBindings(CommandHost host, InteractiveCommandStates states, ShortcutTexts shortcuts)
    {
        _host = host;
        _states = states;
        _shortcuts = shortcuts;
    }

    /// <summary>Gets the command that a surface runs for a command id; it is the same instance for every ask.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <param name="surface">The surface whose rule applies.</param>
    /// <returns>The command.</returns>
    public ICommand GetCommand(string commandId, CommandSurface surface)
    {
        if (!_commands.TryGetValue((commandId, surface), out SurfaceCommand? command))
            _commands.Add((commandId, surface), command = new SurfaceCommand(_host, _states, commandId, surface));

        return command;
    }

    // The panels whose tab is not named as the command id reads.
    private static readonly Dictionary<string, string> s_panelTabTitles = new(StringComparer.Ordinal)
    {
        ["ShowItemBrowser"] = "Items",
        ["ShowImportedGeometryBrowser"] = "Imported Geometry",
        ["ShowTriggerList"] = "Triggers",
        ["ShowTexturePanel"] = "Texturing",
        ["ShowObjectList"] = "Objects in Room",
        ["ShowFlybyTimeline"] = "Flyby timeline"
    };

    /// <summary>Gets the name that the Window menu gives the panel of a command: the title of its tab.</summary>
    /// <param name="commandId">The id of a command of the Window menu.</param>
    /// <returns>The name.</returns>
    public static string GetPanelName(string commandId)
        => s_panelTabTitles.TryGetValue(commandId, out string? title) ? title : commandId.Replace("Show", string.Empty).SplitCamelcase();

    /// <summary>Gets the text of a menu header: the title of the command, and for the panels of the Window menu the name of the panel.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The header, or the id when the host does not know the command.</returns>
    public string GetHeader(string commandId)
    {
        if (!_host.Catalog.TryGetDescriptor(commandId, out CommandDescriptor? descriptor))
            return commandId;

        // The Window menu names a panel, and the command says what it does to it ("Show room options").
        return descriptor.Category == nameof(CommandType.Windows) ? GetPanelName(commandId) : descriptor.Title ?? commandId;
    }

    /// <summary>Binds a menu item to a command.</summary>
    /// <param name="item">The menu item.</param>
    /// <param name="commandId">The id of the command.</param>
    public void BindMenuItem(MenuItem item, string commandId)
    {
        item.Header = GetHeader(commandId);
        item.SetBinding(MenuItem.InputGestureTextProperty, new Binding($"[{commandId}]") { Source = _shortcuts, Mode = BindingMode.OneWay });
        item.Command = GetCommand(commandId, CommandSurface.Menu);

        if (CommandIcons.GetPath(commandId) is { } icon)
            item.Icon = new Image { Source = IconSources.LoadLive(icon) };

        // WPF asks the command of a menu item again only while the menu that holds it is open, and an item under a closed menu takes a notice as "can execute". The rule is also written into the
        // item itself, which WPF combines with the command, so the item is right while its menu is closed, which the search of the menu reads.
        if (_states.HasEnabledRule(commandId, CommandSurface.Menu))
            Follow(item, commandId, CreateEnabledApplier(commandId));

        if (_states.HasVisibilityRule(commandId))
            Follow(item, commandId, CreateVisibilityApplier(commandId));

        if (_states.IsCheckable(commandId))
        {
            item.IsCheckable = true;
            Action<FrameworkElement> applyChecked = CreateCheckedApplier(commandId);

            Follow(item, commandId, applyChecked);
            item.Click += (_, _) => SyncAfterClick(item, applyChecked);
        }
    }

    /// <summary>Binds a toolbar button to a command.</summary>
    /// <param name="button">The button.</param>
    /// <param name="commandId">The id of the command.</param>
    public void BindToolbarButton(ButtonBase button, string commandId)
    {
        string title = _host.Catalog.TryGetDescriptor(commandId, out CommandDescriptor? descriptor) ? descriptor.Title ?? commandId : commandId;

        // The tool tip is the name of the command and, in parentheses, its shortcut, which follows a rebinding of the key.
        button.SetBinding(FrameworkElement.ToolTipProperty, new Binding($"[{commandId}]") { Source = _shortcuts, Mode = BindingMode.OneWay, Converter = new ShortcutToolTipConverter(title) });
        button.Command = GetCommand(commandId, CommandSurface.Toolbar);

        if (button is ToggleButton && (_states.IsCheckable(commandId) || ExtensionCommands.IsExtensionCommand(commandId)))
        {
            Action<FrameworkElement> applyChecked = CreateCheckedApplier(commandId);

            Follow(button, commandId, applyChecked);
            button.Click += (_, _) => SyncAfterClick(button, applyChecked);
        }

        if (_states.GetToolbarIconKey(commandId) is not null)
        {
            Follow(button, commandId, CreateIconApplier(commandId));
        }
    }

    /// <summary>Makes a separator follow the visibility of a command, so that the divider of a group goes with the commands of the group.</summary>
    /// <param name="separator">The separator.</param>
    /// <param name="commandId">The id of the command that the separator follows.</param>
    public void BindSeparator(Separator separator, string commandId)
        => Follow(separator, commandId, CreateVisibilityApplier(commandId));

    // The appliers are made by methods of their own on purpose: a lambda in the method that binds an item would share its closure with the click handler of the item, which captures the item,
    // and the follower would then hold the item alive through its applier. Here a closure holds the table and the id only.
    private Action<FrameworkElement> CreateEnabledApplier(string commandId)
        => element => element.IsEnabled = _states.IsEnabled(commandId, CommandSurface.Menu);

    private Action<FrameworkElement> CreateVisibilityApplier(string commandId)
        => element => element.Visibility = _states.IsVisible(commandId) ? Visibility.Visible : Visibility.Collapsed;

    private Action<FrameworkElement> CreateCheckedApplier(string commandId)
        => element =>
        {
            bool isChecked = IsChecked(commandId);

            if (element is MenuItem menuItem)
                menuItem.IsChecked = isChecked;
            else if (element is ToggleButton toggle)
                toggle.IsChecked = isChecked;
        };

    // A command of an extension has no rule; it says itself whether it is on.
    private bool IsChecked(string commandId)
        => ExtensionCommands.IsExtensionCommand(commandId)
            ? _host.Catalog.TryGetDescriptor(commandId, out CommandDescriptor? descriptor) && descriptor.IsChecked() == true
            : _states.IsChecked(commandId);

    private Action<FrameworkElement> CreateIconApplier(string commandId)
        => element =>
        {
            if (element is ButtonBase { Content: Image image } && _states.GetToolbarIconKey(commandId) is { } key)
                image.Source = IconSources.LoadLive(key);
        };

    // Applies the state now and after every notice for the command id; the element is held weakly, so an item that is dropped is not kept alive by the host.
    private void Follow(FrameworkElement element, string commandId, Action<FrameworkElement> apply)
    {
        var follower = new Follower(_host.Runner, element, commandId, apply);

        apply(element);
        _host.Runner.CommandStateChanged += follower.HandleStateChanged;
    }

    private static void SyncAfterClick(FrameworkElement element, Action<FrameworkElement> apply)
        => element.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() => apply(element)));

    private sealed class Follower(CommandRunner runner, FrameworkElement element, string commandId, Action<FrameworkElement> apply)
    {
        private readonly WeakReference<FrameworkElement> _element = new(element);

        public void HandleStateChanged(object? sender, CommandStateChangedEventArgs e)
        {
            if (!_element.TryGetTarget(out FrameworkElement? target))
            {
                runner.CommandStateChanged -= HandleStateChanged;

                return;
            }

            if (e.CommandId is null || string.Equals(e.CommandId, commandId, StringComparison.Ordinal))
                apply(target);
        }
    }
}
