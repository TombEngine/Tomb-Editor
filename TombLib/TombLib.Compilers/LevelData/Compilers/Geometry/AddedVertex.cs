#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>A corner of a face that an extension added, as a vertex of the compiler and with what its light depends on.</summary>
/// <param name="Vertex">The vertex, with the light that the room gives it without the rooms beside it.</param>
/// <param name="IsPlain">Whether it is the same as a vertex of the face of the sector. Then it is one with that vertex, also where rooms meet.</param>
/// <param name="Edge">The edge of the face of the sector that gives it its light, or <see langword="null"/> when the light is its own.</param>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal readonly record struct AddedVertex<TVertex>(TVertex Vertex, bool IsPlain, AddedVertexEdge<TVertex>? Edge) where TVertex : notnull;

/// <summary>The part of an edge of a face of a sector that a corner of an added face is at.</summary>
/// <param name="First">The vertex at one end.</param>
/// <param name="FirstShare">How much of its light the corner has.</param>
/// <param name="Second">The vertex at the other end.</param>
/// <param name="SecondShare">How much of its light the corner has.</param>
/// <param name="OwnColor">The color of the corner, which the light is multiplied with.</param>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal sealed record AddedVertexEdge<TVertex>(TVertex First, float FirstShare, TVertex Second, float SecondShare, Vector3 OwnColor) where TVertex : notnull;
