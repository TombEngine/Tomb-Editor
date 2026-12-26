using System;
using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Viewport;

/// <summary>What a frame of the 3D view was drawn with: enough to find again the ray of a place in it.</summary>
/// <param name="ViewProjection">The view and projection matrix of the frame.</param>
/// <param name="Width">The width of the view, in pixels.</param>
/// <param name="Height">The height of the view, in pixels.</param>
/// <param name="Room">The room that was selected.</param>
/// <param name="LevelRevision">A number that grows with each change of the level.</param>
public readonly record struct ViewSnapshot(Matrix4x4 ViewProjection, int Width, int Height, Room Room, int LevelRevision)
{
    /// <summary>Gets the ray from the camera through a place in the view.</summary>
    /// <param name="pixel">The place, in pixels from the top left corner.</param>
    /// <returns>The ray, whose direction has the length 1.</returns>
    public Ray GetRay(Vector2 pixel)
        => Ray.GetPickRay(pixel, ViewProjection, Width, Height);

    /// <summary>Tells whether a point is within the picture, in front of the camera. What stands before it does not count.</summary>
    /// <param name="point">The point, in world units.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public bool Contains(Vector3 point)
    {
        Vector4 clip = Vector4.Transform(point, ViewProjection);

        return clip.W > 0.0f && MathF.Abs(clip.X) <= clip.W && MathF.Abs(clip.Y) <= clip.W;
    }

    /// <summary>Tells whether another frame shows the level from the same place: the same camera, size and selected room.</summary>
    /// <param name="other">The other frame.</param>
    /// <returns><see langword="true"/> when the two frames look alike as long as the level does.</returns>
    public bool LooksLike(in ViewSnapshot other)
        => ViewProjection == other.ViewProjection && Width == other.Width && Height == other.Height && ReferenceEquals(Room, other.Room);
}
