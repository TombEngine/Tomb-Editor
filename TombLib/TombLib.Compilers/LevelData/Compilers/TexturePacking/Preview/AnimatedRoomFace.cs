#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.TexturePacking.Preview;

/// <summary>A face of the geometry of a room that is animated in the game.</summary>
/// <param name="FirstVertex">The index of the first vertex of the face in <see cref="RoomGeometry.VertexPositions"/>.</param>
/// <param name="Corners">The corner of the frames that each vertex of the face shows: six for a quad, which is two triangles, and three for a triangle.</param>
/// <param name="Animation">The animation.</param>
public readonly record struct AnimatedRoomFace(int FirstVertex, IReadOnlyList<byte> Corners, FaceAnimation Animation);
