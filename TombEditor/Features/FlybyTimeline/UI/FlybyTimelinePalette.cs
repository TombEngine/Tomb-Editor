#nullable enable

using System.Windows.Media;
using TombEditor.Features.Theming;

namespace TombEditor.Features.FlybyTimeline.UI;

/// <summary>
/// The brushes and pens that <see cref="FlybyTimelineControl"/> draws with, resolved from the DarkUI.WPF tokens.
/// </summary>
/// <remarks>
/// The translucent values keep the look of the former Dark literals: the opacity of each is chosen so that it over the track gives the grey that the
/// literal gave, with the token colour in place of the literal grey.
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

    public required Pen MarkerOutline { get; init; }

    public required Pen CursorLine { get; init; }

    public required Pen CameraCut { get; init; }

    public required Pen GhostMarkerOutline { get; init; }

    public required Pen GridLine { get; init; }

    public required Pen Playhead { get; init; }

    /// <summary>
    /// Resolves the palette from the tokens of the theme that is applied.
    /// </summary>
    public static FlybyTimelinePalette Create() => new()
    {
        Background = TokenBrushes.Get("Brush_Surface_Sunken"),
        Ruler = TokenBrushes.Get("Brush_Surface_Header"),
        RulerText = TokenBrushes.Get("Brush_Text_Muted"),
        Marker = TokenBrushes.Get("Brush_Focus"),
        MarkerSelected = TokenBrushes.Get("Brush_Text_Warning"),
        MarkerError = TokenBrushes.Get("Brush_Text_Error"),
        Track = TokenBrushes.Get("Brush_Surface_Sunken"),
        Selection = TokenBrushes.Get("Brush_Focus", 0.235),
        FreezeRegion = TokenBrushes.Get("Brush_Border_Strong", 0.2),
        CameraCutRegionRuler = TokenBrushes.Get("Brush_Border_Strong", 0.12),
        SpeedCurveFill = TokenBrushes.Get("Brush_Focus", 0.25),
        GhostMarker = TokenBrushes.Get("Brush_Surface_Raised", 0.627),
        MarkerOutline = TokenBrushes.GetPen("Brush_Border_Strong", 2.0),
        CursorLine = TokenBrushes.GetPen("Brush_Border_Strong", 1.0, 0.392),
        CameraCut = TokenBrushes.GetPen("Brush_Border_Strong", 1.0, 0.27),
        GhostMarkerOutline = TokenBrushes.GetPen("Brush_Border_Strong", 2.0, 0.64),
        GridLine = TokenBrushes.GetPen("Brush_Border", 1.0, 0.5),
        Playhead = TokenBrushes.GetPen("Brush_Border_Strong", 2.0, 0.6)
    };
}
