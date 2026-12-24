#nullable enable

using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>An undo step of the mesh editor that holds whether a mesh was hidden.</summary>
internal sealed class MeshHiddenStep : UndoRedoInstance
{
    /// <summary>Initializes a new instance of the <see cref="MeshHiddenStep"/> class.</summary>
    /// <param name="context">The editor.</param>
    /// <param name="node">The place of the mesh in the list, or <see langword="null"/> in an editor of one mesh.</param>
    /// <param name="mesh">The mesh, as it is before the change.</param>
    public MeshHiddenStep(MeshEditorContext context, MeshEditorTreeNode? node, WadMesh mesh)
    {
        bool hidden = mesh.Hidden;

        UndoAction = () =>
        {
            context.Show(node);
            mesh.Hidden = hidden;
        };

        RedoInstance = () => new MeshHiddenStep(context, node, mesh);
    }
}
