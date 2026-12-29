using System.Windows;
using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.StatusBars;

/// <summary>
/// Shows a text whole, or a shorter one when there is no room for it, or none. It holds the <see cref="TextBlock"/> that draws the text.
/// </summary>
public sealed class FittingText : Decorator
{
    /// <summary>The text.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(FittingText), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>The text for less room.</summary>
    public static readonly DependencyProperty ShortTextProperty = DependencyProperty.Register(
        nameof(ShortText), typeof(string), typeof(FittingText), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Gets or sets the text.</summary>
    public string? Text
    {
        get => (string?)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Gets or sets the text that is shown when there is no room for <see cref="Text"/>. Without one, there is nothing between the text and none.</summary>
    public string? ShortText
    {
        get => (string?)GetValue(ShortTextProperty);
        set => SetValue(ShortTextProperty, value);
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size constraint)
    {
        if (Child is not TextBlock block)
            return base.MeasureOverride(constraint);

        if (Fits(block, Text, constraint) || Fits(block, ShortText, constraint))
            return block.DesiredSize;

        block.Text = string.Empty;
        block.Measure(constraint);

        return default;
    }

    private static bool Fits(TextBlock block, string? text, Size room)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        block.Text = text;
        block.Measure(new Size(double.PositiveInfinity, room.Height));

        return block.DesiredSize.Width <= room.Width;
    }
}
