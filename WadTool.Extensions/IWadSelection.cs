using System;
using System.Collections.Generic;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// Tells what is selected in the two lists of the main window. It can be used on any thread.
/// </summary>
public interface IWadSelection
{
    /// <summary>Raised on the UI thread after the selection in a list changed, also when its wad was closed. Several changes in a row can be one notice.</summary>
    event Action<WadPlace> Changed;

    /// <summary>
    /// Gets the selected objects of a wad.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <returns>The slots, in the order of the list; none when nothing is selected or no wad is open there.</returns>
    IReadOnlyList<WadSlot> Get(WadPlace place);
}
