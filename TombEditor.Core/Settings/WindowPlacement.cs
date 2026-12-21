namespace TombEditor.Settings;

/// <summary>
/// Where a window was when it closed: the position of its top-left corner in the pixels of the virtual desktop (relative to the frame of its owner for a
/// window that has one), its size, and whether it was maximized.
/// </summary>
/// <param name="X">The left edge, or <see langword="null"/> while the window was never moved: it then opens where it opens by itself.</param>
/// <param name="Y">The top edge, or <see langword="null"/> while the window was never moved.</param>
/// <param name="Width">The width in pixels; zero when the window takes the size of its content.</param>
/// <param name="Height">The height in pixels; zero when the window takes the size of its content.</param>
/// <param name="IsMaximized">Whether the window was maximized; the position and the size are the ones it returns to.</param>
public sealed record WindowPlacement(int? X, int? Y, int Width, int Height, bool IsMaximized);
