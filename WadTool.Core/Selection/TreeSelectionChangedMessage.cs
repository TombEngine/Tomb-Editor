using System.Collections.Generic;
using TombLib.Wad;
using WadTool.Sessions;

namespace WadTool.Selection;

/// <summary>Sent on the messenger of WadTool after the objects that are selected in the tree of an open wad changed (<see cref="WadTreeSelection"/>).</summary>
/// <param name="Session">The session of the wad of the tree; a recipient compares it with the sessions of the workspace to know the role.</param>
/// <param name="Previous">The ids that were selected before, in the order of the tree.</param>
/// <param name="Current">The ids that are selected now, in the order of the tree.</param>
public sealed record TreeSelectionChangedMessage(WadSession Session, IReadOnlyList<IWadObjectId> Previous, IReadOnlyList<IWadObjectId> Current);
