#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>Works out the light of a corner of an added face after the light of the face of its sector was matched at a portal.</summary>
internal struct FollowerLight
{
    private Vector3 _light;
    private Vector3 _change;

    /// <summary>Adds the share of a vertex of the face of the sector.</summary>
    /// <param name="before">The light of the vertex before the matching.</param>
    /// <param name="after">The light of it afterwards.</param>
    /// <param name="share">The share that the corner has of it.</param>
    public void Add(Vector3 before, Vector3 after, float share)
    {
        _light += after * share;
        _change += (after - before) * share;
    }

    /// <summary>Gets the light of the corner.</summary>
    /// <param name="own">The light that it has without the matching.</param>
    /// <param name="ownColor">Its own color, which the light is multiplied with.</param>
    /// <param name="isOnEdge">Whether it has no light but that of the vertices.</param>
    /// <returns>The light.</returns>
    public readonly Vector3 Get(Vector3 own, Vector3 ownColor, bool isOnEdge)
    {
        Vector3 light = _light * ownColor;

        if (isOnEdge)
            return light;

        // The face can lose or get light that never fell on the corner, such as that of the sun on a side that looks away from it. The corner goes no further than the face.
        return Vector3.Clamp(own + (ownColor * _change), Vector3.Min(own, light), Vector3.Max(own, light));
    }
}
