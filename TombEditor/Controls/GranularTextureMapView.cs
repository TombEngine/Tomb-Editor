#nullable enable

using System;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Controls;

/// <summary>
/// Texture map that overlays a grid of equally sized tiles, each with a color and a label, on top of the texture, snaps the selection to the tiles, and shades the tiles that the
/// selection covers. The dialogs that assign a value to each tile of a texture (bump levels, foot-step sounds) supply the tiles.
/// </summary>
public abstract class GranularTextureMapView : WpfTextureMapView
{
    private const double LabelTextSize = 0.4;
    private const double LabelProportion = 1.0 / 4.0;

    private static readonly Brush s_coverBrush = BrushHelpers.CreateFrozenBrush(Color.FromArgb(128, 15, 15, 200));
    private static readonly Pen s_tileBorderPen = BrushHelpers.CreateFrozenPen(Colors.White, 1.0);

    /// <summary>Gets the width and height of a tile, in texels.</summary>
    protected abstract float Granularity { get; }

    /// <summary>Gets the number of tile columns of a texture.</summary>
    protected abstract int GetTileCountX(LevelTexture texture);

    /// <summary>Gets the number of tile rows of a texture.</summary>
    protected abstract int GetTileCountY(LevelTexture texture);

    /// <summary>Gets the brush and the label of a tile.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="x">The column of the tile.</param>
    /// <param name="y">The row of the tile.</param>
    /// <param name="label">The text that is drawn on the lower part of the tile.</param>
    /// <returns>The brush that fills the lower part of the tile.</returns>
    protected abstract Brush GetTile(LevelTexture texture, int x, int y, out string label);

    protected override float MaxTextureSize => float.PositiveInfinity;
    protected override bool DrawTriangle => false;

    protected override SelectionPrecisionType GetSelectionPrecision(bool singleVertexMovement = false)
        => new(Granularity, true);

    protected override void OnPaintSelection(DrawingContext drawingContext)
    {
        if (base.VisibleTexture is not LevelTexture texture)
            return;

        DrawTiles(drawingContext, texture);
        DrawSelectedTiles(drawingContext);

        base.OnPaintSelection(drawingContext);
    }

    private void DrawTiles(DrawingContext drawingContext, LevelTexture texture)
    {
        // Visible tile range in texture space.
        Vector2 start = FromVisualCoord(new Point(0, 0));
        Vector2 end = FromVisualCoord(new Point(ActualWidth, ActualHeight));

        start = Vector2.Min(texture.Image.Size, Vector2.Max(Vector2.Zero, start));
        end = Vector2.Min(texture.Image.Size, Vector2.Max(Vector2.Zero, end));

        int tileStartX = (int)Math.Floor(start.X / Granularity);
        int tileStartY = (int)Math.Floor(start.Y / Granularity);
        int tileEndX = (int)Math.Ceiling(end.X / Granularity);
        int tileEndY = (int)Math.Ceiling(end.Y / Granularity);

        int tileCountX = GetTileCountX(texture);
        int tileCountY = GetTileCountY(texture);

        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double fontSize = Math.Max(6, LabelTextSize * LabelProportion * Granularity * Math.Min(100, ViewScale));
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);

        for (int y = tileStartY; y < tileEndY; y++)
        {
            for (int x = tileStartX; x < tileEndX; x++)
            {
                if (x < 0 || x >= tileCountX || y < 0 || y >= tileCountY)
                    continue;

                Brush brush = GetTile(texture, x, y, out string label);

                Vector2 tileStartTex = new Vector2(x, y) * Granularity;
                Point tileStart = ToVisualCoord(tileStartTex);
                Point tileEnd = ToVisualCoord(tileStartTex + new Vector2(Granularity));

                double labelTop = tileStart.Y * LabelProportion + tileEnd.Y * (1.0 - LabelProportion);
                var labelArea = new Rect(
                    Math.Min(tileStart.X, tileEnd.X),
                    labelTop,
                    Math.Abs(tileEnd.X - tileStart.X),
                    Math.Abs(tileEnd.Y - labelTop));

                drawingContext.DrawRectangle(brush, null, labelArea);

                drawingContext.DrawCenteredText(
                    label,
                    labelArea,
                    typeface,
                    fontSize,
                    Brushes.Black,
                    pixelsPerDip);

                var tileArea = new Rect(
                    Math.Min(tileStart.X, tileEnd.X),
                    Math.Min(tileStart.Y, tileEnd.Y),
                    Math.Abs(tileEnd.X - tileStart.X),
                    Math.Abs(tileEnd.Y - tileStart.Y));

                drawingContext.DrawRectangle(null, s_tileBorderPen, tileArea);
            }
        }
    }

    // Shades the tiles that the current selection covers.
    private void DrawSelectedTiles(DrawingContext drawingContext)
    {
        if (SelectedTexture.Texture is null)
            return;

        TextureTileRange tiles = TextureTileRange.Of(SelectedTexture, Granularity);

        Point selStart = ToVisualCoord(new Vector2(tiles.XMin, tiles.YMin) * Granularity);
        Point selEnd = ToVisualCoord(new Vector2(tiles.XMax, tiles.YMax) * Granularity);

        var selArea = new Rect(
            Math.Min(selStart.X, selEnd.X),
            Math.Min(selStart.Y, selEnd.Y),
            Math.Abs(selEnd.X - selStart.X),
            Math.Abs(selEnd.Y - selStart.Y));

        drawingContext.DrawRectangle(s_coverBrush, null, selArea);
    }
}
