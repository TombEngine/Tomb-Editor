#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The light that the lights of the rooms and the ambient light give one mesh of an object.</summary>
public interface IMeshLight
{
    /// <summary>Gives the light of a vertex, where 1.0 shows a texture as it is.</summary>
    /// <param name="position">The position of the vertex in the level.</param>
    /// <param name="normal">The normal of the vertex in the level, of length 1.</param>
    Vector3 At(Vector3 position, Vector3 normal);
}
