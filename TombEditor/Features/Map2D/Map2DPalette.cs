#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using TombEditor.Settings;
using TombLib.Rendering;
using TombLib.WPF;
using TombLib.WPF.Theming;

namespace TombEditor.Features.Map2D;

/// <summary>
/// Every color of the 2D map and its depth bar. It is made in one place, from the view colors of the user, the theme and the setting
/// <see cref="ThemeSettings.Map2D"/>.
/// </summary>
/// <remarks>
/// <para>
/// The rooms have the view colors of the user in every look. A look decides only how much of the sheet shines through them.
/// </para>
/// <para>
/// The background of the 2D map is a view color too. While it has its default, the theme gives the sheet; any other color is used as it is. The lines and
/// the texts on the sheet move away from it until they can be read, so they fit a sheet of any color.
/// </para>
/// </remarks>
internal sealed class Map2DPalette
{
    /// <summary>The least contrast of a text to what is behind it.</summary>
    public const double TextContrast = 4.5;

    /// <summary>The least contrast of a line that carries a meaning to what is behind it.</summary>
    public const double LineContrast = 3.0;

    /// <summary>The contrast of the grid to the sheet, which is only just visible.</summary>
    public const double GridContrast = 1.2;

    // A classic grid that is stronger than this on a sheet of the user hides the rooms.
    private const double StrongestGridContrast = 2.0;

    // The text of the theme is used on a sheet where it is as clear as this; black or white is used on the others.
    private const double ThemeTextContrast = 7.0;

    // How far the sheet is from the panels, on the way to black or white. The farther, the more room there is for rooms of different lightness.
    private const double SheetDepth = 0.45;

    private readonly Dictionary<Color, Map2DProbeColors> _probes = [];
    private readonly bool _isClassic;
    private readonly Color _sheet;
    private readonly Color _ink;

    private Map2DPalette(Map2DColors look, ColorScheme colors, Map2DThemeColors theme)
    {
        _isClassic = look == Map2DColors.Classic;
        _sheet = !_isClassic && colors.Color2DBackground == ColorScheme.Default.Color2DBackground ? GetThemeSheet(theme) : GetOpaque(colors.Color2DBackground);
        _ink = _isClassic ? GetBlackOrWhite(_sheet) : GetInk(_sheet, theme);

        Color barFace = _isClassic ? Color.FromRgb(245, 245, 245) : theme.Surface;

        // How much of the sheet shines through a room sets its lightness, by which the kinds of rooms can be told apart without their colors.
        bool isDark = !_isClassic && ColorContrast.GetLuminance(_ink) > ColorContrast.GetLuminance(_sheet);

        Room = CreateBrush(colors.ColorFloor, isDark ? 0.65f : 0.7f);
        RoomBelow = CreateBrush(colors.Color2DRoomsBelow, _isClassic ? 0.7f : 0.85f);
        RoomAbove = CreateBrush(colors.Color2DRoomsAbove, isDark ? 0.75f : 0.47f);
        RoomSelected = CreateBrush(colors.ColorSelection, isDark ? 0.75f : 0.7f);
        RoomMoved = CreateBrush(colors.Color2DRoomsMoved, _isClassic ? 0.28f : 0.6f);
        BarRoom = BrushHelpers.CreateFrozenBrush(colors.ColorFloor.ToWPFColor());
        BarWall = BrushHelpers.CreateFrozenBrush(colors.ColorWall.ToWPFColor());

        Sheet = BrushHelpers.CreateFrozenBrush(_sheet);
        SheetVeil = BrushHelpers.CreateFrozenBrush(WithAlpha(_sheet, 178));
        BarFace = BrushHelpers.CreateFrozenBrush(barFace);

        if (_isClassic)
        {
            // These are the colors of the classic editor. On a sheet of the user where one of them is hard to see, it moves away from the sheet.
            Color grid = Colors.LightGray;
            var number = Color.FromArgb(245, 80, 80, 80);

            if (ColorContrast.GetRatio(grid, _sheet) > StrongestGridContrast)
                grid = MoveToContrast(_sheet, _ink, _sheet, GridContrast);

            GridLine = BrushHelpers.CreateFrozenBrush(grid);
            TenthGridLine = GridLine;
            TenthGridLineThickness = 3.0;
            RoomOutline = BrushHelpers.CreateFrozenBrush(MakeReadable(Colors.Black, LineContrast));
            RoomPortal = new DottedLine(MakeReadable(Color.FromArgb(220, 7, 70, 70), LineContrast));
            SelectionArea = BrushHelpers.CreateFrozenBrush(Color.FromArgb(50, 20, 20, 190));
            SelectionAreaOutline = CreateDashedPen(MakeReadable(Color.FromArgb(200, 20, 20, 190), LineContrast));

            BarOutline = BrushHelpers.CreateFrozenBrush(number);
            BarPortal = new DottedLine(Colors.Black);
            HeightLine = BrushHelpers.CreateFrozenPen(Color.FromRgb(220, 220, 220), 1.0);
            HeightMark = BrushHelpers.CreateFrozenBrush(Color.FromRgb(200, 200, 200));
            Number = BrushHelpers.CreateFrozenBrush(MakeReadable(number, TextContrast));
            Range = BrushHelpers.CreateFrozenBrush(Color.FromArgb(40, 40, 0, 120));
            RangeLimit = BrushHelpers.CreateFrozenPen(MakeReadable(Color.FromArgb(220, 40, 0, 120), TextContrast), 4.0);
            OutsideRangeVeil = BrushHelpers.CreateFrozenBrush(Color.FromArgb(180, 240, 240, 240));
            LockedHatch = CreateHatch(Color.FromArgb(50, 20, 20, 20));
        }
        else
        {
            Color barInk = GetInk(barFace, theme);

            GridLine = BrushHelpers.CreateFrozenBrush(MoveToContrast(_sheet, _ink, _sheet, GridContrast));
            TenthGridLine = BrushHelpers.CreateFrozenBrush(MoveToContrast(_sheet, _ink, _sheet, 1.6));
            TenthGridLineThickness = 1.0;
            RoomOutline = BrushHelpers.CreateFrozenBrush(isDark ? Mix(_sheet, _ink, 0.85) : _ink);
            RoomPortal = new DottedLine(_ink);
            SelectionArea = BrushHelpers.CreateFrozenBrush(WithAlpha(theme.Focus, 48));
            SelectionAreaOutline = CreateDashedPen(MakeReadable(theme.Focus, LineContrast));

            BarOutline = BrushHelpers.CreateFrozenBrush(MoveToContrast(barFace, barInk, barFace, LineContrast));
            BarPortal = new DottedLine(barInk);
            HeightLine = BrushHelpers.CreateFrozenPen(MoveToContrast(barFace, barInk, barFace, GridContrast), 1.0);
            HeightMark = BrushHelpers.CreateFrozenBrush(MoveToContrast(barFace, barInk, barFace, 1.5));
            Number = BrushHelpers.CreateFrozenBrush(MoveToContrast(_sheet, _ink, _sheet, 6.0));
            Range = BrushHelpers.CreateFrozenBrush(WithAlpha(theme.Focus, 48));
            RangeLimit = BrushHelpers.CreateFrozenPen(MakeReadable(theme.Focus, TextContrast), 4.0);
            OutsideRangeVeil = BrushHelpers.CreateFrozenBrush(WithAlpha(barFace, 180));
            LockedHatch = CreateHatch(isDark ? WithAlpha(_sheet, 120) : Color.FromArgb(50, 20, 20, 20));
        }
    }

    /// <summary>Gets the colors that tell the depth probes apart; <see cref="GetProbe"/> makes them readable on the sheet.</summary>
    public static IReadOnlyList<Color> ProbeColors { get; } = [Colors.Crimson, Colors.Purple, Colors.DarkGreen, Colors.Maroon, Colors.DarkOrange, Colors.MidnightBlue];

    /// <summary>Gets the sheet that the map lies on.</summary>
    public SolidColorBrush Sheet { get; }

    /// <summary>Gets the veil of the sheet over the rooms outside of the chosen range of depth.</summary>
    public SolidColorBrush SheetVeil { get; }

    /// <summary>Gets the line at each sector.</summary>
    public SolidColorBrush GridLine { get; }

    /// <summary>Gets the line at each tenth sector.</summary>
    public SolidColorBrush TenthGridLine { get; }

    /// <summary>Gets the thickness of the line at each tenth sector.</summary>
    public double TenthGridLineThickness { get; }

    /// <summary>Gets a room at the height of the selected one.</summary>
    public SolidColorBrush Room { get; }

    /// <summary>Gets a room below the selected one.</summary>
    public SolidColorBrush RoomBelow { get; }

    /// <summary>Gets a room above the selected one.</summary>
    public SolidColorBrush RoomAbove { get; }

    /// <summary>Gets a selected room.</summary>
    public SolidColorBrush RoomSelected { get; }

    /// <summary>Gets a room that is being moved.</summary>
    public SolidColorBrush RoomMoved { get; }

    /// <summary>Gets the outline of a room.</summary>
    public SolidColorBrush RoomOutline { get; }

    /// <summary>Gets the outline of a room at a portal.</summary>
    public DottedLine RoomPortal { get; }

    /// <summary>Gets the hatch over a locked room, on the map and in the depth bar: stripes with free ones between them.</summary>
    public Brush LockedHatch { get; }

    /// <summary>Gets the area that the user is selecting rooms with.</summary>
    public SolidColorBrush SelectionArea { get; }

    /// <summary>Gets the outline of the area that the user is selecting rooms with.</summary>
    public Pen SelectionAreaOutline { get; }

    /// <summary>Gets the face of the depth bar.</summary>
    public SolidColorBrush BarFace { get; }

    /// <summary>Gets the outline of the depth bar and of its rooms.</summary>
    public SolidColorBrush BarOutline { get; }

    /// <summary>Gets the line between two rooms of the depth bar that a portal connects.</summary>
    public DottedLine BarPortal { get; }

    /// <summary>Gets a room of the depth bar whose sector is a floor.</summary>
    public SolidColorBrush BarRoom { get; }

    /// <summary>Gets a room of the depth bar whose sector is a wall.</summary>
    public SolidColorBrush BarWall { get; }

    /// <summary>Gets the line at each click of height.</summary>
    public Pen HeightLine { get; }

    /// <summary>Gets the thick line at each height that has a number.</summary>
    public SolidColorBrush HeightMark { get; }

    /// <summary>Gets the numbers of the heights, which stand on the sheet beside the bar.</summary>
    public SolidColorBrush Number { get; }

    /// <summary>Gets the chosen range of depth.</summary>
    public SolidColorBrush Range { get; }

    /// <summary>Gets the arrows and the numbers of the chosen range, which stand on the sheet beside the bar.</summary>
    public Pen RangeLimit { get; }

    /// <summary>Gets the veil over the rooms of the depth bar outside of the chosen range.</summary>
    public SolidColorBrush OutsideRangeVeil { get; }

    /// <summary>Makes the palette.</summary>
    /// <param name="look">The setting <see cref="ThemeSettings.Map2D"/>.</param>
    /// <param name="colors">The view colors of the user.</param>
    /// <param name="theme">The colors of the theme.</param>
    /// <returns>The palette, whose brushes and pens are frozen.</returns>
    public static Map2DPalette Create(Map2DColors look, ColorScheme colors, Map2DThemeColors theme)
        => new(look, colors, theme);

    /// <summary>Makes a brush more transparent.</summary>
    /// <param name="brush">The brush.</param>
    /// <param name="opacity">The part of its opacity that stays, from 0 to 1.</param>
    /// <returns>The frozen brush.</returns>
    public static SolidColorBrush Fade(SolidColorBrush brush, double opacity)
        => BrushHelpers.CreateFrozenBrush(WithAlpha(brush.Color, (byte)(brush.Color.A * opacity)));

    /// <summary>Gets the colors of a depth probe.</summary>
    /// <param name="color">One of <see cref="ProbeColors"/>.</param>
    /// <returns>The colors.</returns>
    public Map2DProbeColors GetProbe(Color color)
    {
        if (_probes.TryGetValue(color, out Map2DProbeColors? probe))
            return probe;

        Color face = Mix(color, _isClassic ? Colors.White : _sheet, 0.765);
        Color mark = Mix(color, Colors.White, 0.05);
        double textContrast = TextContrast;

        if (_isClassic)
            textContrast = Math.Min(textContrast, ColorContrast.GetRatio(mark, Colors.White)); // The orange one is paler than that on the white sheet.
        else
            mark = MoveToContrast(mark, GetBlackOrWhite(face), face, TextContrast);

        probe = new Map2DProbeColors(
            BrushHelpers.CreateFrozenBrush(face),
            BrushHelpers.CreateFrozenPen(mark, 2.0),
            BrushHelpers.CreateFrozenBrush(MakeReadable(mark, textContrast)),
            BrushHelpers.CreateFrozenBrush(WithAlpha(_isClassic ? color : mark, 60)));

        _probes[color] = probe;

        return probe;
    }

    private static Color GetThemeSheet(Map2DThemeColors theme)
        => Mix(theme.Surface, ColorContrast.GetLuminance(theme.Text) > ColorContrast.GetLuminance(theme.Surface) ? Colors.Black : Colors.White, SheetDepth);

    private static Color GetInk(Color ground, Map2DThemeColors theme)
        => ColorContrast.GetRatio(theme.Text, ground) >= ThemeTextContrast ? theme.Text : GetBlackOrWhite(ground);

    private static Color GetBlackOrWhite(Color ground)
        => ColorContrast.GetRatio(Colors.Black, ground) >= ColorContrast.GetRatio(Colors.White, ground) ? Colors.Black : Colors.White;

    private Color MakeReadable(Color color, double contrast)
        => MoveToContrast(color, _ink, _sheet, contrast);

    // A color that has the contrast already stays exactly as it is, with its transparency; another one moves to the ink until it has it.
    private static Color MoveToContrast(Color color, Color ink, Color ground, double contrast)
    {
        const int Steps = 100;

        Color seen = Mix(ground, WithAlpha(color, 255), color.A / 255.0);

        if (ColorContrast.GetRatio(seen, ground) >= contrast)
            return color;

        for (int step = 1; step < Steps; step++)
        {
            Color mixed = Mix(seen, ink, step / (double)Steps);

            if (ColorContrast.GetRatio(mixed, ground) >= contrast)
                return mixed;
        }

        return ink;
    }

    private static Color Mix(Color first, Color second, double part)
        => Color.FromArgb(MixChannel(first.A, second.A, part), MixChannel(first.R, second.R, part), MixChannel(first.G, second.G, part), MixChannel(first.B, second.B, part));

    private static byte MixChannel(byte first, byte second, double part)
        => (byte)Math.Round((first * (1.0 - part)) + (second * part));

    private static Color WithAlpha(Color color, byte alpha)
        => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static Color GetOpaque(Vector4 color)
        => CreateBrush(color, 1.0f).Color;

    private static SolidColorBrush CreateBrush(Vector4 color, float opacity)
        => (SolidColorBrush)color.ToWPFBrush(opacity);

    private static Pen CreateDashedPen(Color color)
    {
        var pen = new Pen(BrushHelpers.CreateFrozenBrush(color), 1.5) { DashStyle = new DashStyle([3.0, 3.0], 0.0) };

        pen.Freeze();

        return pen;
    }

    private static DrawingBrush CreateHatch(Color color)
    {
        // Five of eight pixels are tinted, along the upward diagonal.
        var stripes = new StreamGeometry();

        using (StreamGeometryContext context = stripes.Open())
        {
            context.BeginFigure(new Point(3.0, 0.0), isFilled: true, isClosed: true);
            context.PolyLineTo([new Point(8.0, 0.0), new Point(0.0, 8.0), new Point(0.0, 3.0)], isStroked: false, isSmoothJoin: false);
            context.BeginFigure(new Point(8.0, 3.0), isFilled: true, isClosed: true);
            context.PolyLineTo([new Point(8.0, 8.0), new Point(3.0, 8.0)], isStroked: false, isSmoothJoin: false);
        }

        var brush = new DrawingBrush(new GeometryDrawing(BrushHelpers.CreateFrozenBrush(color), null, stripes))
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0.0, 0.0, 8.0, 8.0),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0.0, 0.0, 8.0, 8.0),
            ViewboxUnits = BrushMappingMode.Absolute
        };

        brush.Freeze();

        return brush;
    }
}

/// <summary>
/// The colors of one depth probe.
/// </summary>
/// <param name="Face">The disc on the map.</param>
/// <param name="Ring">The ring of the disc and the number in it.</param>
/// <param name="Text">The number over the depth bar, which stands on the sheet.</param>
/// <param name="Range">The chosen range in the depth bar.</param>
internal sealed record Map2DProbeColors(SolidColorBrush Face, Pen Ring, SolidColorBrush Text, SolidColorBrush Range);
