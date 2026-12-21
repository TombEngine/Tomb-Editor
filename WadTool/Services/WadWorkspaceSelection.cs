#nullable enable

using System.Collections.Generic;
using TombLib.Wad;
using WadTool.Selection;
using WadTool.Sessions;

namespace WadTool.Services;

/// <summary>The selection as the commands read it: the main selection of the workspace and the tree selection of the session of each wad.</summary>
public sealed class WadWorkspaceSelection : IWadSelection
{
    private readonly IWadWorkspace _workspace;

    /// <summary>Initializes a new instance of the <see cref="WadWorkspaceSelection"/> class.</summary>
    /// <param name="workspace">The open wads, which hold the selections.</param>
    public WadWorkspaceSelection(IWadWorkspace workspace)
        => _workspace = workspace;

    /// <inheritdoc/>
    public MainSelection? MainSelection
        => _workspace.MainSelection;

    /// <inheritdoc/>
    public IReadOnlyList<IWadObjectId> GetSelectedObjects(WadArea area)
        => _workspace.Get(area) is { } session ? WadTreeSelection.Of(session).Objects : [];
}
