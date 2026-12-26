using System;
using System.Numerics;
using TombLib;

namespace TombEditor.Viewport;

/// <summary>
/// The camera of a drawn frame: where it stands and where it looks, read from the matrix that the frame was drawn with. The cameras of the 3D view store their position, target,
/// direction and angles with different meanings (the orbit camera, the fly camera and the preview of a flyby camera), while the matrix means the same for all of them.
/// </summary>
/// <param name="Position">The position of the camera, in world units.</param>
/// <param name="Direction">The direction that the camera looks toward, of length 1.</param>
/// <param name="HeadingDegrees">The direction that the camera looks toward on the map, in degrees from 0 (toward +Z) turning toward +X, from 0 up to 360, as <see cref="Navigation.LookCamera"/> counts it.</param>
/// <param name="PitchDegrees">How far the camera looks down, in degrees from -90 to 90, as <see cref="Navigation.LookCamera"/> counts it.</param>
/// <param name="RollDegrees">How far the camera is tilted to its right side, in degrees from -180 to 180; 0 for a camera that is upright.</param>
/// <param name="FieldOfViewDegrees">The vertical field of view, in degrees.</param>
public readonly record struct ViewCamera(Vector3 Position, Vector3 Direction, float HeadingDegrees, float PitchDegrees, float RollDegrees, float FieldOfViewDegrees)
{
    // The part of the direction that lies on the map; under it the camera looks straight up or down, and the top of the picture tells the heading.
    private const float StraightDown = 1e-4f;

    /// <summary>Reads the camera of a view and projection matrix.</summary>
    /// <param name="viewProjection">The matrix of a perspective view that looks along its positive depth, as every camera of the editor makes it.</param>
    /// <returns>The camera.</returns>
    public static ViewCamera FromViewProjection(in Matrix4x4 viewProjection)
    {
        var horizontal = new Vector3(viewProjection.M11, viewProjection.M21, viewProjection.M31);
        var vertical = new Vector3(viewProjection.M12, viewProjection.M22, viewProjection.M32);
        var direction = Vector3.Normalize(new Vector3(viewProjection.M14, viewProjection.M24, viewProjection.M34));
        float scaleX = horizontal.Length();
        float scaleY = vertical.Length();
        Vector3 right = horizontal / scaleX;
        Vector3 up = vertical / scaleY;

        // The three rows are 0 at the camera, and their directions are at right angles.
        Vector3 position = -(right * (viewProjection.M41 / scaleX) + up * (viewProjection.M42 / scaleY) + direction * viewProjection.M44);

        float flat = MathF.Sqrt(direction.X * direction.X + direction.Z * direction.Z);
        Vector3 ahead = flat > StraightDown ? direction : direction.Y < 0.0f ? up : -up;
        float heading = ToDegrees(MathF.Atan2(ahead.X, ahead.Z));
        float pitch = ToDegrees(MathF.Asin(Math.Clamp(-direction.Y, -1.0f, 1.0f)));

        return new ViewCamera(
            position,
            direction,
            heading < 0.0f ? heading + 360.0f : heading,
            pitch,
            flat > StraightDown ? GetRoll(direction, right, up) : 0.0f,
            ToDegrees(2.0f * MathF.Atan(1.0f / scaleY)));
    }

    private static float GetRoll(Vector3 direction, Vector3 right, Vector3 up)
    {
        Vector3 levelRight = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, direction));

        return ToDegrees(MathF.Atan2(Vector3.Dot(up, levelRight), Vector3.Dot(right, levelRight)));
    }

    private static float ToDegrees(float radians)
        => radians * (180.0f / MathF.PI);
}
