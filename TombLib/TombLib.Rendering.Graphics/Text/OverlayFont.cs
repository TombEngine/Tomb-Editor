namespace TombLib.Rendering.Graphics.Text;

/// <summary>Overlay font with a character cell height in physical pixels. An unspecified family uses the platform fallback list.</summary>
public readonly record struct OverlayFont(string? Family, float PixelSize, bool Bold);
