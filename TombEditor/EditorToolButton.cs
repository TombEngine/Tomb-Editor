#nullable enable

using System.Windows;
using System.Windows.Controls.Primitives;
using TombEditor.Commands;
using TombLib.WPF.Services;

namespace TombEditor;

/// <summary>
/// Attached property that wires a WPF <see cref="ButtonBase"/> (Button, ToggleButton...) of the toolbar to a command of the command host.
/// </summary>
/// <remarks>
/// <para>
/// The button runs the command through the host, shows the title and the shortcut of the command as its tool tip, is enabled as the toolbar rule of the command says, and a
/// <see cref="ToggleButton"/> is pressed while the toggle is on (the configuration flag, the editor mode, the fly mode, the selected portal or the flip map of the selected room;
/// see <see cref="EditorSurfaceBindings"/> and <see cref="InteractiveCommandStates"/>). The flags and the modes that a toggle shows are declared in the buttons of the toolbar
/// (<c>ToolbarButtonRegistry</c>).
/// </para>
/// </remarks>
public static class EditorToolButton
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command",
        typeof(string),
        typeof(EditorToolButton),
        new PropertyMetadata(null, OnCommandChanged));

    public static string? GetCommand(DependencyObject obj) => (string?)obj.GetValue(CommandProperty);
    public static void SetCommand(DependencyObject obj, string? value) => obj.SetValue(CommandProperty, value);

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ButtonBase button || e.NewValue is not string commandName || string.IsNullOrWhiteSpace(commandName))
            return;

        ServiceLocator.GetService<EditorSurfaceBindings>()?.BindToolbarButton(button, commandName);
    }
}
