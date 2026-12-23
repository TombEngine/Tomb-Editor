namespace TombLib.Rendering.Graphics.Text;

/// <summary>The size that a font is drawn at, in whole pixels.</summary>
/// <param name="PixelsPerEm">The em size.</param>
/// <param name="Ascent">The distance from the top of a line to its baseline.</param>
/// <param name="LineSpacing">The distance between consecutive baselines.</param>
internal readonly record struct GlyphSize(int PixelsPerEm, int Ascent, int LineSpacing);
