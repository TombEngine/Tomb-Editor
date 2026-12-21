#nullable enable

using System.Collections.Generic;
using TombLib.Wad;

namespace WadTool.Services;

/// <summary>The objects that the user selected in the two trees of the main window, which a command reads when it runs without ids.</summary>
/// <remarks>
/// It reads the main selection of the workspace and the tree selection of the session of each wad when it is asked (<see cref="WadWorkspaceSelection"/>); the trees of the main window
/// report to those.
/// </remarks>
public interface IWadSelection
{
    /// <summary>Gets the object that is shown and edited: the first selected object of the tree that the user used last, or <see langword="null"/>.</summary>
    MainSelection? MainSelection { get; }

    /// <summary>Gets the ids of the objects that are selected in one tree.</summary>
    /// <param name="area">The tree: the destination wad or the source wad.</param>
    /// <returns>The ids, in the order of the tree; none when nothing is selected or no wad is open there.</returns>
    IReadOnlyList<IWadObjectId> GetSelectedObjects(WadArea area);
}
