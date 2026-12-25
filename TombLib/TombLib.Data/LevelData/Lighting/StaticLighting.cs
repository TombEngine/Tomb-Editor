#nullable enable

using System;
using System.Numerics;
using TombLib.Wad;

namespace TombLib.LevelData.Lighting;

/// <summary>Lights the vertices of a static from the lights and the ambient light that the static editor gives it.</summary>
public static class StaticLighting
{
    /// <summary>
    /// Gives every vertex of the mesh of a static the shade that its ambient light and its lights make. A light shines on the vertices whose normal faces it, weaker with the distance, up to
    /// its radius. The shades that the mesh had are lost.
    /// </summary>
    /// <param name="wadStatic">The static, whose mesh changes in place.</param>
    /// <param name="world">Where the static stands to its lights, or <see langword="null"/> when it is not moved.</param>
    /// <param name="normals">How the normals turn and tilt with the static, or <see langword="null"/> when it is not turned.</param>
    public static void Apply(WadStatic wadStatic, Matrix4x4? world = null, Matrix4x4? normals = null)
    {
        var mesh = wadStatic.Mesh;
        float ambient = wadStatic.AmbientLight / 255.0f;

        mesh.VertexColors.Clear();

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
        {
            float shade = ambient;
            var position = Vector3.Transform(mesh.VertexPositions[i], world ?? Matrix4x4.Identity);
            var normal = i < mesh.VertexNormals.Count ? mesh.VertexNormals[i] : Vector3.Zero;

            if (normal.LengthSquared() > 0.0f)
            {
                normal = Vector3.Normalize(Vector3.TransformNormal(normal, normals ?? Matrix4x4.Identity));

                foreach (var light in wadStatic.Lights)
                    shade += GetShade(light, position, normal);
            }

            mesh.VertexColors.Add(new Vector3(Math.Min(shade, 1.0f)));
        }
    }

    private static float GetShade(WadLight light, Vector3 position, Vector3 normal)
    {
        var delta = light.Position - position;
        float radius = light.Radius * Level.SectorSizeUnit;
        float squared = delta.LengthSquared();

        if (radius <= 0.0f || squared <= 0.0f || squared >= radius * radius)
            return 0.0f;

        float distance = MathF.Sqrt(squared);
        float cosine = Vector3.Dot(normal, delta) / distance;

        return cosine > 0.0f ? cosine * light.Intensity * (1.0f - distance / radius) : 0.0f;
    }
}
