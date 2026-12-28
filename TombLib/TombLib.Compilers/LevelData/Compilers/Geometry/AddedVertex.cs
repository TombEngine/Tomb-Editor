#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>A corner of a face that an extension added, as a vertex of the compiler and with what its light depends on.</summary>
/// <param name="Vertex">The vertex, with the light that the room gives it without the rooms beside it.</param>
/// <param name="IsPlain">Whether it is the same as a vertex of the face of the sector. Then it is one with that vertex, also where rooms meet.</param>
/// <param name="Place">Where it is on the face of the sector, or <see langword="null"/> when the light of the room does not change it.</param>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal readonly record struct AddedVertex<TVertex>(TVertex Vertex, bool IsPlain, AddedVertexPlace? Place) where TVertex : notnull;

/// <summary>
/// The place of a corner of an added face between the vertices of the face of its sector (the ends), of which it has a share of the light. The same place seen from two sectors is the same value: the
/// ends are in the order of their numbers in the <see cref="AddedVertexMerger{TVertex}"/>, and those without a share are left out.
/// </summary>
/// <param name="First">The number of the first end.</param>
/// <param name="Second">The number of the second end, or <see cref="None"/>.</param>
/// <param name="Third">The number of the third end, or <see cref="None"/>.</param>
/// <param name="Shares">The shares of the three ends, zero for one that is left out.</param>
/// <param name="IsOnEdge">Whether the corner lies on the outer edge of the face of the sector, so that its light is only that of the ends.</param>
/// <param name="OwnColor">The color of the corner, which the light is multiplied with.</param>
internal readonly record struct AddedVertexPlace(int First, int Second, int Third, Vector3 Shares, bool IsOnEdge, Vector3 OwnColor)
{
    /// <summary>The number of an end that there is not.</summary>
    public const int None = -1;
}
