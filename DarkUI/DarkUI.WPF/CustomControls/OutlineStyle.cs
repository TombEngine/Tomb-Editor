namespace DarkUI.WPF.CustomControls;

/// <summary>The line style of the outline that <see cref="ControlChrome"/> draws above its content.</summary>
public enum OutlineStyle
{
    /// <summary>A continuous line.</summary>
    Solid,

    /// <summary>Dashes three line widths long with gaps of two.</summary>
    Dashed,

    /// <summary>Dots one line width long, with gaps of one, so that a high-contrast theme can tell hover, focus and selection apart by more than colour.</summary>
    Dotted
}
