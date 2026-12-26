#nullable enable

using System.Collections.Generic;
using TombLib.Graphics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.RoomMeshes;

/// <summary>Reads the texture of a face of an imported geometry, as both compilers write it.</summary>
internal static class ImportedGeometryTexture
{
    /// <summary>Gets the texture area of a triangle.</summary>
    /// <param name="geometry">The imported geometry.</param>
    /// <param name="mesh">The mesh of its model.</param>
    /// <param name="submesh">The part of the mesh with the material of the triangle.</param>
    /// <param name="firstIndex">The place of the first corner of the triangle in the indices of the submesh.</param>
    /// <param name="pageSize">The size of a texture page, for a model whose texture coordinates are those of whole pages.</param>
    public static TextureArea Of(ImportedGeometryInstance geometry, ImportedGeometryMesh mesh, Submesh submesh, int firstIndex, int pageSize)
    {
        List<int> indices = submesh.Indices;

        var texture = new TextureArea
        {
            DoubleSided = submesh.Material.DoubleSided,
            BlendMode = submesh.Material.AdditiveBlending ? BlendMode.Additive : BlendMode.Normal,
            Texture = submesh.Material.Texture,
            TexCoord0 = mesh.Vertices[indices[firstIndex]].UV,
            TexCoord1 = mesh.Vertices[indices[firstIndex + 1]].UV,
            TexCoord2 = mesh.Vertices[indices[firstIndex + 2]].UV,
            TexCoord3 = mesh.Vertices[indices[firstIndex + 2]].UV
        };

        if (geometry.Model.Info.MappedUV)
            texture.SetParentArea(pageSize);

        texture.ClampToBounds();
        return texture;
    }
}
