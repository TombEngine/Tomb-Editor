#nullable enable

using System;
using System.Linq;
using System.Numerics;
using Assimp;

namespace TombLib.GeometryIO.Importers;

/// <summary>
/// Tells whether the normals of a mesh come from the file. On import, Assimp gives every mesh without normals the flat normals of its faces, and says nothing about it.
/// </summary>
/// <param name="context">The context that imported the file.</param>
/// <param name="fileName">The path of the file.</param>
internal sealed class AssimpFileNormals(AssimpContext context, string fileName)
{
    // Allows for the rounding of normals in text files.
    private const float FlatCosine = 0.9999f;

    // The file as it is, without the steps that Assimp takes after reading. It is read only when a mesh leaves the question open.
    private readonly Lazy<Scene> _unprocessed = new(() => context.ImportFile(fileName, PostProcessSteps.None));

    /// <summary>Finds out whether the file has normals for a mesh.</summary>
    /// <param name="mesh">The mesh, as Assimp prepared it.</param>
    /// <returns><see langword="true"/> if the normals of the mesh come from the file.</returns>
    public bool Has(Mesh mesh)
    {
        if (!mesh.HasNormals)
            return false;

        // Only flat normals can be made up. A model can also be flat on purpose, and only the file knows.
        return !IsFlat(mesh)
            || _unprocessed.Value.Meshes.Any(original => original.HasNormals && original.MaterialIndex == mesh.MaterialIndex && original.Name == mesh.Name);
    }

    private static bool IsFlat(Mesh mesh)
        => mesh.Faces.TrueForAll(face =>
        {
            if (face.IndexCount < 3)
                return true;

            Vector3 origin = mesh.Vertices[face.Indices[0]];
            Vector3 flat = Vector3.Normalize(Vector3.Cross(mesh.Vertices[face.Indices[1]] - origin, mesh.Vertices[face.Indices[^1]] - origin));

            // A face without an area has no direction, which counts as flat.
            return face.Indices.TrueForAll(index => !(MathF.Abs(Vector3.Dot(flat, Vector3.Normalize(mesh.Normals[index]))) < FlatCosine));
        });
}
