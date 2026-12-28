#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The light of a mesh in the games that measure the strength and the direction of each light once for the whole mesh.</summary>
/// <param name="ambientLight">The light that every vertex has.</param>
/// <param name="lights">The lights as they reach the mesh.</param>
internal sealed class DirectedMeshLight(Vector3 ambientLight, IReadOnlyList<DirectedMeshLight.Ray> lights) : IMeshLight
{
    /// <inheritdoc/>
    public Vector3 At(Vector3 position, Vector3 normal)
    {
        Vector3 light = ambientLight;

        foreach (Ray ray in lights)
        {
            float cosine = Vector3.Dot(normal, ray.ToLight);

            light += ray.Color * ray.Facing switch
            {
                Facing.FrontOnly => MathF.Max(cosine, 0.0f),
                Facing.AllAround => (cosine + 1.0f) / 2.0f,
                _ => (cosine + 1.0f) / 2.0f * ((cosine + 1.0f) / 2.0f)
            };
        }

        return light;
    }

    /// <summary>How the light of a vertex depends on the angle to the light.</summary>
    internal enum Facing
    {
        /// <summary>The cosine, and nothing for a vertex that faces away.</summary>
        FrontOnly,

        /// <summary>From all in front, over the half at the side, to nothing behind.</summary>
        AllAround,

        /// <summary>The square of <see cref="AllAround"/>.</summary>
        AllAroundSquared
    }

    /// <summary>A light as it reaches a mesh.</summary>
    /// <param name="ToLight">The direction to the light, of length 1.</param>
    /// <param name="Color">The light of a vertex that faces it.</param>
    /// <param name="Facing">What a vertex gets that does not face it.</param>
    internal readonly record struct Ray(Vector3 ToLight, Vector3 Color, Facing Facing);
}
