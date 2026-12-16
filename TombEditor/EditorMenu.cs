#nullable enable

using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TombEditor.Commands;
using TombLib.Icons;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF.Services;

namespace TombEditor;

/// <summary>
/// Attached properties that wire a WPF <see cref="MenuItem"/> to a command of the command host.
/// </summary>
/// <remarks>
/// Usage: <c>&lt;MenuItem editor:EditorMenu.Command="NewLevel" /&gt;</c>. The attached property sets the header (the title of the command, or for the
/// panels of the Window menu the name of the panel), binds the shortcut that the key bindings give the command, runs the command through the host when the item is clicked, and keeps
/// the item enabled, shown and checked as the rules of the menu say (<see cref="EditorSurfaceBindings"/>). A separator with <see cref="FollowCommandProperty"/> is shown while the menu
/// item of that command is.
/// </remarks>
public static class EditorMenu
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command",
        typeof(string),
        typeof(EditorMenu),
        new PropertyMetadata(null, OnCommandChanged));

    public static string? GetCommand(DependencyObject obj) => (string?)obj.GetValue(CommandProperty);
    public static void SetCommand(DependencyObject obj, string? value) => obj.SetValue(CommandProperty, value);

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not MenuItem menuItem || e.NewValue is not string commandName || string.IsNullOrWhiteSpace(commandName))
            return;

        // Without the container (a design surface) the entry stays a static placeholder, so the XAML still parses.
        ServiceLocator.GetService<EditorSurfaceBindings>()?.BindMenuItem(menuItem, commandName);
    }

    /// <summary>Shows the shortcut of a command as the gesture text of a menu item that is not bound to a command, and follows a rebinding of the key.</summary>
    /// <param name="menuItem">The menu item.</param>
    /// <param name="commandName">The name of the command.</param>
    public static void BindShortcut(MenuItem menuItem, string commandName)
    {
        if (ServiceLocator.GetService<ShortcutTexts>() is not { } shortcuts)
            return;

        menuItem.SetBinding(MenuItem.InputGestureTextProperty, new Binding($"[{commandName}]") { Source = shortcuts, Mode = BindingMode.OneWay });
    }

    /// <summary>Makes a separator follow the visibility of a command, such as the divider that belongs to the step height items.</summary>
    public static readonly DependencyProperty FollowCommandProperty = DependencyProperty.RegisterAttached(
        "FollowCommand",
        typeof(string),
        typeof(EditorMenu),
        new PropertyMetadata(null, OnFollowCommandChanged));

    public static string? GetFollowCommand(DependencyObject obj) => (string?)obj.GetValue(FollowCommandProperty);
    public static void SetFollowCommand(DependencyObject obj, string? value) => obj.SetValue(FollowCommandProperty, value);

    private static void OnFollowCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Separator separator || e.NewValue is not string commandName || string.IsNullOrWhiteSpace(commandName))
            return;

        ServiceLocator.GetService<EditorSurfaceBindings>()?.BindSeparator(separator, commandName);
    }

    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached(
        "Icon",
        typeof(string),
        typeof(EditorMenu),
        new PropertyMetadata(null, OnIconChanged));

    public static string? GetIcon(DependencyObject obj) => (string?)obj.GetValue(IconProperty);
    public static void SetIcon(DependencyObject obj, string? value) => obj.SetValue(IconProperty, value);

    private static void OnIconChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not MenuItem menuItem || e.NewValue is not string iconPath || string.IsNullOrWhiteSpace(iconPath))
            return;

        menuItem.Icon = new Image { Source = IconSources.LoadLive(iconPath) };
    }
}
