#nullable enable

using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Documents;
using WadTool.Sessions;

namespace WadTool.Services;

/// <summary>The open wads as the commands read them: the wads of the two roles of the workspace, the reference level and the document state of the destination.</summary>
public sealed class WadWorkspaceDocument : IWadDocument
{
    private readonly IWadWorkspace _workspace;
    private readonly IReferenceLevelService _referenceLevel;

    /// <summary>Initializes a new instance of the <see cref="WadWorkspaceDocument"/> class.</summary>
    /// <param name="workspace">The open wads.</param>
    /// <param name="referenceLevel">The reference level.</param>
    public WadWorkspaceDocument(IWadWorkspace workspace, IReferenceLevelService referenceLevel)
    {
        _workspace = workspace;
        _referenceLevel = referenceLevel;
    }

    /// <inheritdoc/>
    public Wad2? DestinationWad
        => _workspace.Destination?.Wad;

    /// <inheritdoc/>
    public Wad2? SourceWad
        => _workspace.Source?.Wad;

    /// <inheritdoc/>
    public Level? ReferenceLevel
        => _referenceLevel.Level;

    /// <inheritdoc/>
    public bool HasUnsavedChanges
        => _workspace.Destination is { } destination && WadDocumentState.Of(destination).HasUnsavedChanges;
}
