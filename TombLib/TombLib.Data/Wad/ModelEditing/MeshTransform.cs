#nullable enable

using System;
using System.Numerics;

namespace TombLib.Wad.ModelEditing;

/// <summary>A scale along the axes of a mesh, a rotation and a move, which a mesh gets in this order.</summary>
/// <param name="Scale">The factors along the axes of the mesh, each greater than zero.</param>
/// <param name="Rotation">The pitch, the yaw and the roll in radians.</param>
/// <param name="Position">The distance that the mesh moves.</param>
public readonly record struct MeshTransform(Vector3 Scale, Vector3 Rotation, Vector3 Position)
{
    /// <summary>Gets a value indicating whether nothing changes.</summary>
    public bool IsNone => this == new MeshTransform(Vector3.One, Vector3.Zero, Vector3.Zero);

    /// <summary>Gets the transform of the vertices.</summary>
    public Matrix4x4 Vertices => Matrix4x4.CreateScale(Scale) * TurnMatrix * Matrix4x4.CreateTranslation(Position);

    /// <summary>
    /// Gets the transform of the normals. A scale that differs between the axes tilts a surface, so its normal takes the inverse factors, and has to get its length back; the same scale along all
    /// axes changes no direction.
    /// </summary>
    public Matrix4x4 Normals => ScaleFactors.IsUniform(Scale) ? TurnMatrix : Matrix4x4.CreateScale(Vector3.One / Scale) * TurnMatrix;

    private Matrix4x4 TurnMatrix => Matrix4x4.CreateFromYawPitchRoll(Rotation.Y, Rotation.X, Rotation.Z);

    /// <summary>Changes a mesh in place: its vertices, its normals, its box and its sphere.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <remarks>A sphere that was calculated from the mesh is calculated again when the factors differ. Any other one moves with the mesh and gets the mean factor.</remarks>
    public void Apply(WadMesh mesh)
    {
        if (IsNone)
            return;

        bool isUniform = ScaleFactors.IsUniform(Scale);
        var sphere = mesh.BoundingSphere;
        bool isCalculated = !isUniform && mesh.VertexPositions.Count > 0 && IsNear(sphere, mesh.CalculateBoundingSphere());
        var vertices = Vertices;
        var normals = Normals;

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
            mesh.VertexPositions[i] = Vector3.Transform(mesh.VertexPositions[i], vertices);

        for (int i = 0; i < mesh.VertexNormals.Count; i++)
        {
            var normal = mesh.VertexNormals[i];
            var turned = Vector3.TransformNormal(normal, normals);

            mesh.VertexNormals[i] = isUniform || normal == Vector3.Zero ? turned : Vector3.Normalize(turned) * normal.Length();
        }

        if (mesh.VertexPositions.Count > 0)
            mesh.BoundingBox = mesh.CalculateBoundingBox();

        mesh.BoundingSphere = isCalculated ? mesh.CalculateBoundingSphere() : new BoundingSphere(Vector3.Transform(sphere.Center, vertices), sphere.Radius * ScaleFactors.GetMean(Scale));
    }

    // Some programs store rounded spheres.
    private static bool IsNear(BoundingSphere first, BoundingSphere second)
        => Vector3.Distance(first.Center, second.Center) <= 1.0f && Math.Abs(first.Radius - second.Radius) <= 1.0f;
}
