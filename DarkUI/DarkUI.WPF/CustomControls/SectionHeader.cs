using System.Windows;
using System.Windows.Controls;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// The header band of a section: the band of <c>SectionGroupBoxFlat</c> as a control of its own, for a header that does not wrap its content (a pane title over a view that the pane owns).
/// It is drawn in the section header colour with a hairline under it. While <see cref="IsActive"/> is <see langword="true"/> it takes the checked overlay, the same look that the group box
/// has while the keyboard focus is inside it, so every section reads alike.
/// </summary>
public class SectionHeader : ContentControl
{
    /// <summary>Identifies the <see cref="IsActive"/> dependency property.</summary>
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(SectionHeader), new PropertyMetadata(false));

    static SectionHeader()
        => DefaultStyleKeyProperty.OverrideMetadata(typeof(SectionHeader), new FrameworkPropertyMetadata(typeof(SectionHeader)));

    /// <summary>Gets or sets a value indicating whether the section that the header belongs to is the active one, usually because the keyboard focus is inside it.</summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }
}
