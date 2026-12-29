#nullable enable

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace TombLib.WPF.Controls.Problems;

/// <summary>A button that shows or hides the problems of one severity in a list and says how many there are. Its tool tip is also its name for a screen reader.</summary>
public sealed class SeverityFilterButton : ToggleButton
{
    /// <summary>Identifies the <see cref="Severity"/> property.</summary>
    public static readonly DependencyProperty SeverityProperty = SeverityCount.SeverityProperty.AddOwner(
        typeof(SeverityFilterButton), new PropertyMetadata(ProblemSeverity.Error, static (button, e) => ((SeverityFilterButton)button)._count.Severity = (ProblemSeverity)e.NewValue));

    /// <summary>Identifies the <see cref="Count"/> property.</summary>
    public static readonly DependencyProperty CountProperty = SeverityCount.CountProperty.AddOwner(
        typeof(SeverityFilterButton), new PropertyMetadata(0, static (button, e) => ((SeverityFilterButton)button)._count.Count = (int)e.NewValue));

    private readonly SeverityCount _count = new();

    /// <summary>Initializes a new instance of the <see cref="SeverityFilterButton"/> class.</summary>
    public SeverityFilterButton()
    {
        Content = _count;

        SetResourceReference(StyleProperty, "ToggleButtonFlat");
        _ = SetBinding(AutomationProperties.NameProperty, new Binding(nameof(ToolTip)) { RelativeSource = RelativeSource.Self });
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
}
