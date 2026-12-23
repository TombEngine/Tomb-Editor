#nullable enable

using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace TombLib.WPF;

/// <summary>
/// Where a program keeps the places of its windows between runs, by the key of each window (<see cref="WindowConfiguration"/>).
/// </summary>
public interface IWindowPlacementStore
{
    /// <summary>
    /// Reads where a window was.
    /// </summary>
    /// <param name="key">The key of the window.</param>
    /// <returns>The place; a part that the store keeps nothing for is <see langword="null"/>.</returns>
    StoredWindowPlacement Read(string key);

    /// <summary>
    /// Keeps where a window is.
    /// </summary>
    /// <param name="key">The key of the window.</param>
    /// <param name="placement">The place; a part that is <see langword="null"/> is left as the store has it.</param>
    void Write(string key, StoredWindowPlacement placement);
}

/// <summary>
/// The place of a window as a store keeps it.
/// </summary>
/// <param name="Position">
/// The top-left corner in the pixels of the virtual desktop, relative to the frame of the owner for an owned window (<see cref="RememberedWindowPosition"/>);
/// (-1,-1) for a window that was never moved, which opens where its start location puts it.
/// </param>
/// <param name="Size">The size, which only a window that is not sized by its content takes.</param>
/// <param name="IsMaximized">Whether the window was maximized; the position and the size are the ones it returns to.</param>
public sealed record StoredWindowPlacement(Point? Position, Size? Size, bool? IsMaximized);
