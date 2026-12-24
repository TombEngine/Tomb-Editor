#nullable enable

using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>
/// An undo step of the mesh editor that holds a copy of a mesh before an edit. The copy goes back into the mesh itself, so every object that shares the mesh and the other steps of it
/// follow; an imported mesh leaves its place to the mesh that was there. The images of the textures are shared.
/// </summary>
internal sealed class MeshContentStep : UndoRedoInstance
{
    /// <summary>Initializes a new instance of the <see cref="MeshContentStep"/> class.</summary>
    /// <param name="context">The editor.</param>
    /// <param name="node">The place of the mesh in the list, or <see langword="null"/> in an editor of one mesh.</param>
    /// <param name="mesh">The mesh, as it is before the edit.</param>
    public MeshContentStep(MeshEditorContext context, MeshEditorTreeNode? node, WadMesh mesh)
    {
        WadMesh content = mesh.Clone();

        UndoAction = () =>
        {
            context.Show(node);
            mesh.TakeContent(content);
            context.Panel?.ShowRestored(mesh);
        };

        RedoInstance = () => new MeshContentStep(context, node, context.MeshIn(node) ?? mesh);
    }
}
