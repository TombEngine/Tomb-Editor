#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// How the vertices that only added faces use get their light where rooms meet. They change nothing about the light of the faces of the sectors: they do not take part in the matching
/// (<see cref="PortalShadeMatcher{TColor}"/>). Those on an edge of a face of a sector follow its two ends afterwards, so the light of the edge is the same on both sides, divided or not.
/// </summary>
/// <param name="Vertices">The indices of the vertices.</param>
/// <param name="EdgeVertices">Those that lie on an edge and are lit by the room.</param>
/// <param name="MissingEnds">Ends of edges that no face of the room has. They take part in the matching behind the vertices of the room, but are not written.</param>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal sealed record AddedVertexLight<TVertex>(IReadOnlySet<int> Vertices, IReadOnlyList<EdgeVertex> EdgeVertices, IReadOnlyList<TVertex> MissingEnds) where TVertex : notnull;

/// <summary>A vertex of an added face that lies on an edge of a face of a sector.</summary>
/// <param name="Vertex">Its index.</param>
/// <param name="First">The index of the vertex at one end, which is behind those of the room for a missing end.</param>
/// <param name="FirstShare">How much of the light of the first end it has.</param>
/// <param name="Second">The index of the vertex at the other end.</param>
/// <param name="SecondShare">How much of the light of the second end it has.</param>
/// <param name="OwnColor">Its own color, which the light is multiplied with.</param>
internal readonly record struct EdgeVertex(int Vertex, int First, float FirstShare, int Second, float SecondShare, Vector3 OwnColor);
