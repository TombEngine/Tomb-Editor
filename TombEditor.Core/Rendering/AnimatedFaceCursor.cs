#nullable enable

using System;
using TombLib.LevelData.Compilers.TexturePacking.Preview;

namespace TombEditor.Rendering;

/// <summary>Finds the animation of each triangle of a room, for a walk over all triangles in their order.</summary>
/// <param name="faces">The animated faces in the order of their vertices.</param>
internal ref struct AnimatedFaceCursor(ReadOnlySpan<(AnimatedRoomFace Face, AnimatedFacePictures Pictures)> faces)
{
    private ReadOnlySpan<(AnimatedRoomFace Face, AnimatedFacePictures Pictures)> _faces = faces;

    /// <summary>Gets the pictures of a triangle.</summary>
    /// <param name="triangle">The number of the triangle, which is not before that of the last call.</param>
    /// <returns>The pictures, or <see langword="null"/> when the triangle stands still.</returns>
    public AnimatedFacePictures? Find(int triangle)
    {
        int vertex = triangle * 3;

        while (!_faces.IsEmpty && _faces[0].Face.FirstVertex + _faces[0].Face.Corners.Count <= vertex)
            _faces = _faces[1..];

        return !_faces.IsEmpty && _faces[0].Face.FirstVertex <= vertex ? _faces[0].Pictures : null;
    }
}
