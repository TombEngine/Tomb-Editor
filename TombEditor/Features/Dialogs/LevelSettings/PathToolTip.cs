#nullable enable

using System.Windows;
using System.Windows.Controls;
using LevelSettingsData = TombLib.LevelData.LevelSettings;

namespace TombEditor.Features.Dialogs.LevelSettings;

/// <summary>Attached behavior that shows the absolute path of the path in a text box or a cell as its tooltip.</summary>
public static class PathToolTip
{
    // An element without a tooltip never asks for one, so it holds this until the path is known.
    private const string Placeholder = " ";

    public static readonly DependencyProperty SettingsProperty = DependencyProperty.RegisterAttached(
        "Settings", typeof(LevelSettingsData), typeof(PathToolTip), new PropertyMetadata(null, OnSettingsChanged));

    /// <summary>Gets the settings whose path variables the path can hold.</summary>
    public static LevelSettingsData? GetSettings(DependencyObject element) => (LevelSettingsData?)element.GetValue(SettingsProperty);

    public static void SetSettings(DependencyObject element, LevelSettingsData? value) => element.SetValue(SettingsProperty, value);

    private static void OnSettingsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not FrameworkElement element)
            return;

        element.ToolTipOpening -= OnToolTipOpening;

        if (e.NewValue is null)
            return;

        element.ToolTip = Placeholder;
        element.ToolTipOpening += OnToolTipOpening;
    }

    // The path is resolved when the tooltip opens, so it follows the text and every path variable.
    private static void OnToolTipOpening(object sender, ToolTipEventArgs e)
    {
        var element = (FrameworkElement)sender;

        string? path = element switch
        {
            TextBox textBox => textBox.Text,
            TextBlock textBlock => textBlock.Text,
            _ => null
        };

        string? absolutePath = string.IsNullOrEmpty(path) ? null : GetSettings(element)?.MakeAbsolute(path);

        element.ToolTip = string.IsNullOrEmpty(absolutePath) ? Placeholder : absolutePath;
        e.Handled = string.IsNullOrEmpty(absolutePath);
    }
}
