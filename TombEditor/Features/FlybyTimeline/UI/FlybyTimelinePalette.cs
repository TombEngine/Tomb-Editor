#nullable enable

using System.Windows.Media;
using DarkUI.WPF;

namespace TombEditor.Features.FlybyTimeline.UI;

/// <summary>
/// The brushes and pens that <see cref="FlybyTimelineControl"/> draws with, resolved from the DarkUI.WPF tokens.
/// </summary>
/// <remarks>
/// The translucent values keep the look of the former Dark literals: the opacity of each is chosen so that it over the track gives the gray that the
/// literal gave, with the token color in place of the literal gray.
/// </remarks>
public sealed class FlybyTimelinePalette
{
    private FlybyTimelinePalette() { }

    public required Brush Background { get; init; }

    public required Brush Ruler { get; init; }

    public required Brush RulerText { get; init; }

    public required Brush Marker { get; init; }

    public required Brush MarkerSelected { get; init; }

    public required Brush MarkerError { get; init; }

    public required Brush Track { get; init; }

    public required Brush Selection { get; init; }

    public required Brush FreezeRegion { get; init; }

    public required Brush CameraCutRegionRuler { get; init; }

    public required Brush SpeedCurveFill { get; init; }

    public required Brush GhostMarker { get; init; }

    public required Brush DragLabel { get; init; }

    public required Brush DragLabelText { get; init; }

    public required Pen MarkerOutline { get; init; }

    public required Pen CursorLine { get; init; }

    public required Pen CameraCut { get; init; }

    public required Pen GhostMarkerOutline { get; init; }

    public required Pen GridLine { get; init; }

    public required Pen Playhead { get; init; }

    public required Pen DragLabelOutline { get; init; }

    /// <summary>
    /// Resolves the palette from the tokens of the theme that is applied.
    /// </summary>
    public static FlybyTimelinePalette Create() => new()
    {
        Background = ThemeTokens.Brush("Brush_Surface_Sunken"),
        Ruler = ThemeTokens.Brush("Brush_Surface_Header"),
        RulerText = ThemeTokens.Brush("Brush_Text_Muted"),
        Marker = ThemeTokens.Brush("Brush_Focus"),
        MarkerSelected = ThemeTokens.Brush("Brush_Text_Warning"),
        MarkerError = ThemeTokens.Brush("Brush_Text_Error"),
        Track = ThemeTokens.Brush("Brush_Surface_Sunken"),
        Selection = ThemeTokens.Brush("Brush_Focus", 0.235),
        FreezeRegion = ThemeTokens.Brush("Brush_Border_Strong", 0.2),
        CameraCutRegionRuler = ThemeTokens.Brush("Brush_Border_Strong", 0.12),
        SpeedCurveFill = ThemeTokens.Brush("Brush_Focus", 0.25),
        GhostMarker = ThemeTokens.Brush("Brush_Surface_Raised", 0.627),
        DragLabel = ThemeTokens.Brush("Brush_Surface_Raised"),
        DragLabelText = ThemeTokens.Brush("Brush_Text"),
        MarkerOutline = ThemeTokens.Pen("Brush_Border_Strong", 2.0),
        CursorLine = ThemeTokens.Pen("Brush_Border_Strong", 1.0, 0.392),
        CameraCut = ThemeTokens.Pen("Brush_Border_Strong", 1.0, 0.27),
        GhostMarkerOutline = ThemeTokens.Pen("Brush_Border_Strong", 2.0, 0.64),
        GridLine = ThemeTokens.Pen("Brush_Border", 1.0, 0.5),
        Playhead = ThemeTokens.Pen("Brush_Border_Strong", 2.0, 0.6),
        DragLabelOutline = ThemeTokens.Pen("Brush_Border_Strong", 1.0)
    };
}
