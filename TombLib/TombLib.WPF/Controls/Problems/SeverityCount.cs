#nullable enable

using DarkUI.WPF;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace TombLib.WPF.Controls.Problems;

/// <summary>The number of the problems of one severity beside its icon, for a filter button or a status bar. The number has the text color of the control that the element is in.</summary>
public sealed class SeverityCount : StackPanel
{
    /// <summary>Identifies the <see cref="Severity"/> property.</summary>
    public static readonly DependencyProperty SeverityProperty = SeverityIcon.SeverityProperty.AddOwner(
        typeof(SeverityCount), new PropertyMetadata(ProblemSeverity.Error, static (element, e) => ((SeverityCount)element)._icon.Severity = (ProblemSeverity)e.NewValue));

    /// <summary>Identifies the <see cref="Count"/> property.</summary>
    public static readonly DependencyProperty CountProperty = DependencyProperty.Register(
        nameof(Count), typeof(int), typeof(SeverityCount), new PropertyMetadata(0, static (element, _) => ((SeverityCount)element).ShowCount()));

    private readonly SeverityIcon _icon = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _text = new() { Margin = new Thickness(5.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Initializes a new instance of the <see cref="SeverityCount"/> class.</summary>
    public SeverityCount()
    {
        Orientation = Orientation.Horizontal;
        TextBlockForeground.SetInherit(this, true);

        _ = Children.Add(_icon);
        _ = Children.Add(_text);

        ShowCount();
    }

    /// <summary>Gets or sets the severity.</summary>
    public ProblemSeverity Severity
    {
        get => (ProblemSeverity)GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    /// <summary>Gets or sets the number of the problems.</summary>
    public int Count
    {
        get => (int)GetValue(CountProperty);
        set => SetValue(CountProperty, value);
    }

    private void ShowCount()
        => _text.Text = Count.ToString(CultureInfo.CurrentCulture);
}
