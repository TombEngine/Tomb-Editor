namespace TombIDE.Core.Settings;

/// <summary>
/// Where the main window was when it closed: its rectangle in the physical pixels of the virtual desktop (the bounds it returns to when it is maximized) and whether it was maximized.
/// </summary>
/// <param name="X">The distance of the left edge from the top-left corner of the primary screen; negative for a screen to the left of it. <see langword="null"/> when the position is not known (the size comes from the old IDE): the window is centered.</param>
/// <param name="Y">The distance of the top edge from the top-left corner of the primary screen; negative for a screen above it. <see langword="null"/> when the position is not known.</param>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="IsMaximized">Whether the window was maximized.</param>
public sealed record WindowPlacement(int? X, int? Y, int Width, int Height, bool IsMaximized);
