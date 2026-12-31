using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// Tells what is selected in the two lists of the main window, and selects something else. It can be used on any thread. Selecting does not change a wad.
/// Only WadTool implements it, and a later version can add members.
/// </summary>
/// <example>
/// Selects every static of the destination wad that has no faces, so the user can look at them and delete them:
/// <code>
/// OpenWad? wad = await wads.ReadAsync(WadPlace.Destination);
///
/// if (wad is not null)
///     selection.Select(WadPlace.Destination, [.. wad.Objects.Where(item =&gt; item.Slot.Kind == WadObjectKind.Static &amp;&amp; item.PolygonCount == 0).Select(item =&gt; item.Slot)]);
/// </code>
/// </example>
public interface IWadSelection
{
    /// <summary>Raised on the UI thread after the selection in a list changed, also when its wad was closed. Several changes in a row can be one notice.</summary>
    event Func<WadSelectionNotice, Task> Changed;

    /// <summary>
    /// Gets the selected objects of a wad.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <returns>The slots, in the order of the list; none when nothing is selected or no wad is open there.</returns>
    IReadOnlyList<WadSlot> Get(WadPlace place);

    /// <summary>
    /// Selects objects in the list of a wad, as a click does: the 3D view shows the first one, and the commands of the program work with them.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="slots">The slots, or an empty list for none. Their order does not matter: the list keeps its own.</param>
    /// <exception cref="ArgumentException">The wad has nothing in one of the slots.</exception>
    /// <exception cref="InvalidOperationException">No wad is open in the place.</exception>
    void Select(WadPlace place, IReadOnlyList<WadSlot> slots);
}

/// <summary>
/// Tells that something else is selected in a list. The selection has it by then.
/// </summary>
/// <param name="Place">The place of the wad.</param>
public sealed record WadSelectionNotice(WadPlace Place);
