#nullable enable

using System;
using System.Numerics;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The light of each vertex of an object, as it is at one moment, for a view of the level. 1.0 shows a texture as it is.</summary>
public abstract class VertexLight
{
    /// <summary>Gets the number of vertices that have a light. The vertices of several meshes are counted one after another.</summary>
    public abstract int VertexCount { get; }

    /// <summary>Gets the number of the first vertex as the backs of double-sided faces have it, or 0 when the back of a face has the light of its front.</summary>
    public virtual int BackStart => 0;

    /// <summary>Tells whether another light of the same object is the same, without calculating it.</summary>
    /// <param name="other">The other light.</param>
    public abstract bool IsSameAs(VertexLight other);

    /// <summary>Calculates the light of vertices that follow one another. Several threads can do that at once. <see cref="Join"/> has to follow once all are calculated.</summary>
    /// <param name="start">The number of the first vertex.</param>
    /// <param name="light">Gets the light of the vertices.</param>
    public abstract void Calculate(int start, Span<Vector3> light);

    /// <summary>Gives the vertices that the level file joins to one the same light.</summary>
    /// <param name="light">The calculated light of all vertices.</param>
    /// <param name="earlier">An earlier light of the same object, which can spare the search for these vertices.</param>
    public virtual void Join(Span<Vector3> light, VertexLight? earlier) { }
}
