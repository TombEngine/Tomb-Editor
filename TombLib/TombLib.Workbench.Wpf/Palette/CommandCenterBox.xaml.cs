using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.Palette;

/// <summary>
/// The command center at the right end of a toolbar or menu row: a box that looks like a search field and opens a palette. The host decides which one: TombIDE opens the files mode, as Ctrl+P does,
/// and Tomb Editor opens the commands.
/// </summary>
/// <remarks>
/// It is a button, not a text box: a click, Enter or Space runs the command of the palette, so the recent items and the modes are the ones of the key. The hint
/// is the current binding of that command, so a rebound key shows. The box shrinks to its icon when the window is narrow (<see cref="IsCompact"/>). It takes the keyboard focus when it is clicked
/// (<c>Focusable</c> is <see langword="true"/>); a host that wants the focus to stay where it is, such as a 3D view that the palette gives it back to, sets <c>Focusable</c> to <see langword="false"/>.
/// </remarks>
public sealed partial class CommandCenterBox : Button
{
    /// <summary>
    /// Identifies the <see cref="Placeholder"/> property.
    /// </summary>
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(nameof(Placeholder), typeof(string), typeof(CommandCenterBox), new PropertyMetadata(string.Empty));

    /// <summary>
    /// Identifies the <see cref="Hint"/> property.
    /// </summary>
    public static readonly DependencyProperty HintProperty = DependencyProperty.Register(nameof(Hint), typeof(string), typeof(CommandCenterBox), new PropertyMetadata(string.Empty));

    /// <summary>
    /// Identifies the <see cref="IsCompact"/> property.
    /// </summary>
    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(nameof(IsCompact), typeof(bool), typeof(CommandCenterBox), new PropertyMetadata(false, static (d, e) => ((CommandCenterBox)d).Width = (bool)e.NewValue ? CompactWidth : FullWidth));

    private const double FullWidth = 260.0;
    private const double CompactWidth = 30.0;

    private readonly Func<string> _getHint;
    private readonly Func<string> _getTooltip;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandCenterBox"/> class.
    /// </summary>
    /// <param name="placeholder">The text of the box ("Go to file or command").</param>
    /// <param name="run">Opens the palette.</param>
    /// <param name="getHint">Returns the current key of the command that opens the palette.</param>
    /// <param name="getTooltip">Returns the tooltip, with the current keys of the palettes that the host offers.</param>
    public CommandCenterBox(string placeholder, Action run, Func<string> getHint, Func<string> getTooltip)
    {
        InitializeComponent();

        _getHint = getHint;
        _getTooltip = getTooltip;

        Placeholder = placeholder;
        AutomationProperties.SetName(this, placeholder);

        Click += (_, _) => run();

        Refresh();
    }

    /// <summary>
    /// Gets or sets the text of the box.
    /// </summary>
    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    /// <summary>
    /// Gets or sets the key that the box shows at its right end.
    /// </summary>
    public string Hint
    {
        get => (string)GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the box shows its icon only.
    /// </summary>
    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    /// <summary>
    /// Reads the keys again, after a key was rebound.
    /// </summary>
    public void Refresh()
    {
        Hint = _getHint();
        ToolTip = _getTooltip();
    }
}
