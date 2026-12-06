using System.Text.RegularExpressions;

namespace R8Codemod;

/// <summary>
/// The keys of the overlay pair: the opaque pair and the hover, press and checked opacities. The plan migrates them by hand (slices I2 and I7), and
/// <c>HostOverlayPairTests</c> counts them with this same definition.
/// </summary>
internal static partial class OverlayPairKeys
{
    /// <summary>Gets whether a resource key is a key of the overlay pair.</summary>
    public static bool IsMatch(string key)
        => Pattern().IsMatch(key);

    [GeneratedRegex(@"^(?:Brush_|Color_)?(?:(?:Hover|Press|Checked|Hovered|Pressed)Highlight|Legacy_Overlay_\w+)$|^Opacity_\w*Highlight$")]
    private static partial Regex Pattern();
}
