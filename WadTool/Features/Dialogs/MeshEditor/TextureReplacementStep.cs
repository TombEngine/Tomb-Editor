#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>An undo step of the mesh editor for a texture that was replaced in every mesh: the faces that used it, and both textures, whose images are shared.</summary>
internal sealed class TextureReplacementStep : UndoRedoInstance
{
    /// <summary>Initializes a new instance of the <see cref="TextureReplacementStep"/> class.</summary>
    /// <param name="uses">The meshes with the indices of the faces that used the texture.</param>
    /// <param name="before">The texture that was replaced.</param>
    /// <param name="after">The texture that replaced it.</param>
    /// <param name="replace">Gives the faces another texture.</param>
    public TextureReplacementStep(IReadOnlyList<(WadMesh Mesh, int[] Faces)> uses, Texture before, Texture after, Action<IReadOnlyList<(WadMesh Mesh, int[] Faces)>, Texture> replace)
    {
        UndoAction = () => replace(uses, before);
        RedoInstance = () => new TextureReplacementStep(uses, after, before, replace);
    }
}
