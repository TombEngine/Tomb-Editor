namespace TombEditor.Settings;

/// <summary>
/// A point in pixels, such as the place of a floating toolbox over the 3D view.
/// </summary>
/// <param name="X">The distance from the left edge, in pixels.</param>
/// <param name="Y">The distance from the top edge, in pixels.</param>
public readonly record struct PixelPoint(int X, int Y);
