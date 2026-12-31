namespace DarkUI.WPF.CustomControls;

/// <summary>The outline of the frame that <see cref="ControlChrome"/> draws.</summary>
public enum ChromeShape
{
    /// <summary>A rectangle, with the corners of <see cref="System.Windows.Controls.Border.CornerRadius"/>.</summary>
    Rectangle,

    /// <summary>An ellipse that fills the bounds, such as the box of a radio button. <see cref="System.Windows.Controls.Border.CornerRadius"/> is ignored, and the bevel is not drawn.</summary>
    Ellipse
}
