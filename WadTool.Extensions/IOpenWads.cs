using System;

namespace WadTool.Extensions;

/// <summary>
/// Tells about the wads that are open in WadTool. It can be used on any thread.
/// </summary>
/// <remarks>
/// The events are raised on the UI thread, shortly after what they tell: when WadTool has finished it, so <see cref="Get"/> gives the wad as it is then. Several changes in a row can be one notice.
/// </remarks>
public interface IOpenWads
{
    /// <summary>Raised after a wad was opened or made. The first save of a new wad raises it too, before <see cref="Saved"/>, because WadTool reads the wad back from its file.</summary>
    event Action<WadPlace> Opened;

    /// <summary>Raised after a wad was closed and no other one took its place.</summary>
    event Action<WadPlace> Closed;

    /// <summary>Raised after the objects of a wad changed, also by an undo.</summary>
    event Action<WadPlace> Changed;

    /// <summary>Raised after a wad was saved.</summary>
    event Action<WadPlace> Saved;

    /// <summary>
    /// Reads an open wad.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <returns>The wad as it is now, which does not follow later changes, or <see langword="null"/> when none is open there.</returns>
    OpenWad? Get(WadPlace place);
}
