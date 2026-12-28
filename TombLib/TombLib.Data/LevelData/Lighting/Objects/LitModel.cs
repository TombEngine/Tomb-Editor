#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Wad;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The meshes of an object in the pose in which it is lit. Two lights of the same object can only be the same when they are made for the same instance of this class.</summary>
/// <param name="parts">The meshes.</param>
/// <param name="center">The center of the box around the first frame, relative to the object.</param>
public sealed class LitModel(IReadOnlyList<LitModel.Part> parts, Vector3 center)
{
    /// <summary>Gets the meshes. Their vertices are counted one after another.</summary>
    public IReadOnlyList<Part> Parts { get; } = parts;

    /// <summary>Gets the center of the box around the first frame, relative to the object.</summary>
    public Vector3 Center { get; } = center;

    /// <summary>Gets the number of the vertices of all meshes.</summary>
    public int VertexCount { get; } = parts.Sum(static part => part.Mesh.VertexPositions.Count);

    /// <summary>A mesh of the object.</summary>
    /// <param name="mesh">The mesh. It is only read.</param>
    /// <param name="transform">Its place in the object.</param>
    /// <param name="isLitByNormals">Whether the game lights it, and does not show the colors of its vertices alone.</param>
    public sealed class Part(WadMesh mesh, Matrix4x4 transform, bool isLitByNormals)
    {
        /// <summary>Gets the mesh.</summary>
        public WadMesh Mesh { get; } = mesh;

        /// <summary>Gets the place of the mesh in the object.</summary>
        public Matrix4x4 Transform { get; } = transform;

        /// <summary>Gets a value indicating whether the game lights the mesh, and does not show the colors of its vertices alone.</summary>
        public bool IsLitByNormals { get; } = isLitByNormals;

        /// <summary>Gets the normals of the vertices. A mesh without them gets the ones that the compilers calculate for it.</summary>
        public IReadOnlyList<Vector3> Normals { get; } = isLitByNormals ? NormalsOf(mesh) : [];

        private static IReadOnlyList<Vector3> NormalsOf(WadMesh mesh)
        {
            if (mesh.HasNormals)
                return mesh.VertexNormals;

            WadMesh copy = mesh.Clone();
            copy.CalculateNormals();
            return copy.VertexNormals;
        }
    }
}
