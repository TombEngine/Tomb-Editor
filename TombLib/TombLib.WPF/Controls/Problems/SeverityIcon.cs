#nullable enable

using System.Windows;
using System.Windows.Controls;
using TombLib.Icons;

namespace TombLib.WPF.Controls.Problems;

/// <summary>The icon of the severity of a problem, which follows the theme.</summary>
public sealed class SeverityIcon : Image
{
    /// <summary>Identifies the <see cref="Severity"/> property.</summary>
    public static readonly DependencyProperty SeverityProperty = DependencyProperty.Register(
        nameof(Severity), typeof(ProblemSeverity), typeof(SeverityIcon), new PropertyMetadata(ProblemSeverity.Error, static (icon, _) => ((SeverityIcon)icon).ShowIcon()));

    /// <summary>Initializes a new instance of the <see cref="SeverityIcon"/> class.</summary>
    public SeverityIcon()
    {
        Width = 14.0;
        Height = 14.0;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;

        ShowIcon();
    }

    /// <summary>Gets or sets the severity.</summary>
    public ProblemSeverity Severity
    {
        get => (ProblemSeverity)GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    /// <summary>Gets the icon of a severity, for <see cref="IconSources"/>.</summary>
    /// <param name="severity">The severity.</param>
    /// <returns>The path of the icon.</returns>
    public static string GetPath(ProblemSeverity severity) => severity switch
    {
        ProblemSeverity.Error => "General/severity-error",
        ProblemSeverity.Warning => "General/severity-warning",
        _ => "General/severity-info"
    };

    private void ShowIcon()
        => Source = IconSources.LoadLive(GetPath(Severity));
}
