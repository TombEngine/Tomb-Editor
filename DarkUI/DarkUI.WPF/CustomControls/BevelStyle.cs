namespace DarkUI.WPF.CustomControls;

/// <summary>The two-tone frame that <see cref="ControlChrome"/> can draw inside its border thickness, as the Classic theme does.</summary>
public enum BevelStyle
{
    /// <summary>No bevel: the border is drawn with <see cref="System.Windows.Controls.Border.BorderBrush"/>, as <see cref="System.Windows.Controls.Border"/> does.</summary>
    None,

    /// <summary>The top and left edges take <see cref="ControlChrome.LightEdgeBrush"/> and the bottom and right edges take <see cref="ControlChrome.DarkEdgeBrush"/>, as a button that stands out.</summary>
    Raised,

    /// <summary>The two edge brushes swap sides, as a pressed button or a text box that is set into its surface.</summary>
    Sunken
}
