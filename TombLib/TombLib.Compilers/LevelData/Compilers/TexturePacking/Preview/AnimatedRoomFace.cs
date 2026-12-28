#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.TexturePacking.Preview;

/// <summary>A face of a room that is animated in the game.</summary>
/// <param name="Face">The face in the list of the room.</param>
/// <param name="Corners">The corner of the frames that each vertex of the face shows: six for a quad, which is two triangles, and three for a triangle.</param>
/// <param name="Animation">The animation.</param>
public readonly record struct AnimatedRoomFace(RoomFace Face, IReadOnlyList<byte> Corners, FaceAnimation Animation)
{
    /// <summary>Gets the index of the first vertex of the face in the list of the room.</summary>
    public int FirstVertex => Face.FirstVertex;
}
