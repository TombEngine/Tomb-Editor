using System.Text.RegularExpressions;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The keys of the overlay pair: the opaque pair and the hover, press and checked opacities. <c>HostOverlayPairTests</c> counts the reads of these
/// keys in the hosts with this definition.
/// </summary>
internal static partial class OverlayPairKeys
{
    /// <summary>Gets whether a resource key is a key of the overlay pair.</summary>
    public static bool IsMatch(string key)
        => Pattern().IsMatch(key);

    [GeneratedRegex(@"^(?:Brush_|Color_)?(?:(?:Hover|Press|Checked|Hovered|Pressed)Highlight|Legacy_Overlay_\w+)$|^Opacity_\w*Highlight$")]
    private static partial Regex Pattern();
}
