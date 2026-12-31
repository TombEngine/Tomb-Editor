#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.AddedFaces;

namespace TombLib.LevelData.Compilers.TexturePacking.Preview;

/// <summary>A face of a room that is animated in the game: one of a sector, or one that an extension added.</summary>
/// <param name="FirstVertex">The index of its first vertex in the list of the room. Those of added faces are counted behind the others (<see cref="AddedRoomTriangle.FirstVertex"/>).</param>
/// <param name="Corners">The corner of the frames that each vertex of the face shows: six for a quad, which is two triangles, and three for a triangle.</param>
/// <param name="Animation">The animation.</param>
/// <param name="IsDoubleSided">Whether the back of the face is drawn too.</param>
public readonly record struct AnimatedRoomFace(int FirstVertex, IReadOnlyList<byte> Corners, FaceAnimation Animation, bool IsDoubleSided);
