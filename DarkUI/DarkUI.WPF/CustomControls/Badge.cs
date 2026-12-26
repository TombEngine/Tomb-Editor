using System.Windows;
using System.Windows.Controls;

namespace DarkUI.WPF.CustomControls;

/// <summary>
/// A small label that sits next to something it counts or names: the number of problems beside a heading, the version of a project, a backup mark. The implicit style is the count badge,
/// a pill with a filled face; the keyed style <c>ChipBadge</c> is the chip, a transparent face with a frame and a small radius. Both take the foreground of the badge for the text of
/// their content, and neither is a tab stop.
/// </summary>
public class Badge : ContentControl
{
    static Badge()
        => DefaultStyleKeyProperty.OverrideMetadata(typeof(Badge), new FrameworkPropertyMetadata(typeof(Badge)));
}
