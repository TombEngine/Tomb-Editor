#nullable enable

using System;
using System.Globalization;
using System.Windows.Data;
using TombLib.Workbench.Wpf.Commands;

namespace TombEditor.Commands;

/// <summary>
/// Turns the shortcut of a command (<see cref="ShortcutTexts"/>) into the tool tip of its button: the name of the command and, in parentheses, the shortcut.
/// </summary>
/// <param name="text">The name of the command, which is the tool tip of a command that has no shortcut.</param>
public sealed class ShortcutToolTipConverter(string text) : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string { Length: > 0 } shortcut ? $"{text} ({shortcut})" : text;

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException("The tool tip is one-way.");
}
