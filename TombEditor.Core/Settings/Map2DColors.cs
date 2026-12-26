#nullable enable

namespace TombEditor.Settings;

/// <summary>
/// Where the 2D map takes the colors that are no view colors from: its sheet, its lines and its texts.
/// </summary>
public enum Map2DColors
{
    /// <summary>From the color theme of the window.</summary>
    MatchTheme = 0,

    /// <summary>The light colors that the map has always had, in every theme.</summary>
    Classic = 1
}
