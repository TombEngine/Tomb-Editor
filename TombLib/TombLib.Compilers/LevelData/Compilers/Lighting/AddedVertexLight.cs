#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// How the vertices that only added faces use get their light where rooms meet. They change nothing about the light of the faces of the sectors: they do not take part in the matching
/// (<see cref="PortalShadeMatcher{TColor}"/>). Those that the room lights follow it afterwards, so a divided face goes over into the other room as the whole one does.
/// </summary>
/// <param name="UnmatchedVertices">The indices of the vertices, and of those <paramref name="MissingEnds"/> that do not take part in the matching either.</param>
/// <param name="Followers">Those that the room lights. A vertex can be there more than once, and has the light of the last one that the matching reached.</param>
/// <param name="MissingEnds">
/// Ends that no face of the room has. They come behind the vertices of the room, but are not written. Those of covered faces take part in the matching, because the whole face did.
/// </param>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal sealed record AddedVertexLight<TVertex>(IReadOnlySet<int> UnmatchedVertices, IReadOnlyList<PortalLightFollower> Followers, IReadOnlyList<TVertex> MissingEnds) where TVertex : notnull;

/// <summary>A vertex of an added face, and the vertices of the face of the sector around it (the ends) whose light it follows.</summary>
/// <param name="Vertex">Its index.</param>
/// <param name="First">The index of the first end, which is behind the vertices of the room for a missing end, or <see cref="NoEnd"/>.</param>
/// <param name="Second">The index of the second end, or <see cref="NoEnd"/>.</param>
/// <param name="Third">The index of the third end, or <see cref="NoEnd"/>.</param>
/// <param name="Shares">How much of the light of each end it has.</param>
/// <param name="IsOnEdge">Whether it has no light but that of the ends. Another one has its own light, which gets the change of the ends as far as the face has it.</param>
/// <param name="OwnColor">Its own color, which the light is multiplied with.</param>
internal readonly record struct PortalLightFollower(int Vertex, int First, int Second, int Third, Vector3 Shares, bool IsOnEdge, Vector3 OwnColor)
{
    /// <summary>The index of an end that there is not.</summary>
    public const int NoEnd = -1;

    /// <summary>Gets the index of an end.</summary>
    /// <param name="number">The number of the end, from 0 to 2.</param>
    public int EndAt(int number)
        => number == 0 ? First : number == 1 ? Second : Third;
}
