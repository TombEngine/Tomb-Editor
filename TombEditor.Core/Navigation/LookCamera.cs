using System;
using System.Numerics;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Navigation;

/// <summary>
/// The camera of a look at the level: an orbit camera around a target point, as the camera of the editor is, given by the direction it looks in, how far it looks down and its distance from
/// the target. It belongs to the look alone and never to a view of the user.
/// </summary>
/// <remarks>
/// <para>
/// The heading is the compass direction that the camera looks toward, in degrees: 0 looks toward +Z, 90 toward +X, 180 toward -Z and 270 toward -X (with the default directions of the
/// editor, +Z is north and +X is east). The pitch is how far the camera looks down, in degrees: 90 looks straight down, 0 is level and -90 looks straight up.
/// </para>
/// <para>
/// The camera of the editor turns the same way: its rotation around Y is the heading plus 180 degrees (the side that the camera sits on), and its rotation around X is the pitch. The
/// reset of the camera of the editor looks at 0 degrees with 0.6 radians (about 34 degrees) of pitch, which are the defaults here.
/// </para>
/// </remarks>
/// <param name="Target">The point that the camera looks at, in world units.</param>
/// <param name="HeadingDegrees">The direction that the camera looks toward, in degrees from 0 (toward +Z) turning toward +X, from 0 up to 360.</param>
/// <param name="PitchDegrees">How far the camera looks down, in degrees from -90 to 90.</param>
/// <param name="Distance">The distance of the camera from the target, in world units.</param>
/// <param name="FieldOfViewDegrees">The vertical field of view, in degrees.</param>
public readonly record struct LookCamera(Vector3 Target, float HeadingDegrees, float PitchDegrees, float Distance, float FieldOfViewDegrees)
{
    /// <summary>The heading of the reset of the camera of the editor, in degrees.</summary>
    public const float DefaultHeadingDegrees = 0.0f;

    /// <summary>The pitch of the reset of the camera of the editor (0.6 radians), in degrees.</summary>
    public const float DefaultPitchDegrees = 0.6f * 180.0f / MathF.PI;

    /// <summary>The field of view of the editor by default, in degrees.</summary>
    public const float DefaultFieldOfViewDegrees = 50.0f;

    /// <summary>The narrowest field of view, in degrees.</summary>
    public const float MinFieldOfViewDegrees = 10.0f;

    /// <summary>The widest field of view, in degrees.</summary>
    public const float MaxFieldOfViewDegrees = 120.0f;

    /// <summary>The shortest distance of the camera from its target, in world units.</summary>
    public const float MinDistance = 1.0f;

    /// <summary>The longest distance of the camera from its target, in world units: the far plane of the projection of the editor.</summary>
    public const float MaxDistance = 1000000.0f;

    /// <summary>Gets the position of the camera, in world units.</summary>
    public Vector3 Position
    {
        get
        {
            float heading = ToRadians(HeadingDegrees);
            float pitch = ToRadians(PitchDegrees);
            var towardTarget = new Vector3(MathF.Cos(pitch) * MathF.Sin(heading), -MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Cos(heading));

            return Target - towardTarget * Distance;
        }
    }

    /// <summary>Frames what a focus of the editor frames, from the given angles.</summary>
    /// <param name="focus">The point to look at and the distance that fits what is shown.</param>
    /// <param name="headingDegrees">The direction that the camera looks toward, in degrees.</param>
    /// <param name="pitchDegrees">How far the camera looks down, in degrees from -90 to 90.</param>
    /// <param name="fieldOfViewDegrees">The vertical field of view, in degrees.</param>
    /// <returns>The camera.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An angle, the distance or the field of view is out of its range.</exception>
    public static LookCamera Orbit(ViewFocus focus, float headingDegrees, float pitchDegrees, float fieldOfViewDegrees)
        => Create(focus.Target, headingDegrees, pitchDegrees, focus.Distance, fieldOfViewDegrees);

    /// <summary>Makes a camera at a position that looks at a target.</summary>
    /// <param name="position">The position of the camera, in world units.</param>
    /// <param name="target">The point that the camera looks at, in world units.</param>
    /// <param name="fieldOfViewDegrees">The vertical field of view, in degrees.</param>
    /// <returns>The camera.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The two points are closer than <see cref="MinDistance"/> or farther apart than <see cref="MaxDistance"/>, or the field of view is out of its range.</exception>
    public static LookCamera FromPoints(Vector3 position, Vector3 target, float fieldOfViewDegrees)
    {
        Vector3 offset = target - position;
        float distance = offset.Length();

        if (!(distance >= MinDistance && distance <= MaxDistance))
            throw new ArgumentOutOfRangeException(nameof(target), distance, $"The camera and its target are {distance} units apart, not from {MinDistance} to {MaxDistance}.");

        float pitch = ToDegrees(MathF.Asin(Math.Clamp(-offset.Y / distance, -1.0f, 1.0f)));

        // Straight up or down, the heading is not defined by the points: the camera keeps the default one.
        float heading = MathF.Abs(offset.X) + MathF.Abs(offset.Z) < distance * 1e-6f ? DefaultHeadingDegrees : ToDegrees(MathF.Atan2(offset.X, offset.Z));

        return Create(target, heading, pitch, distance, fieldOfViewDegrees);
    }

    /// <summary>Makes a camera from its parts, checking their ranges.</summary>
    /// <param name="target">The point that the camera looks at, in world units.</param>
    /// <param name="headingDegrees">The direction that the camera looks toward, in degrees; any value, turned into 0 up to 360.</param>
    /// <param name="pitchDegrees">How far the camera looks down, in degrees from -90 to 90.</param>
    /// <param name="distance">The distance of the camera from the target, in world units.</param>
    /// <param name="fieldOfViewDegrees">The vertical field of view, in degrees.</param>
    /// <returns>The camera.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is out of its range.</exception>
    public static LookCamera Create(Vector3 target, float headingDegrees, float pitchDegrees, float distance, float fieldOfViewDegrees)
    {
        if (!float.IsFinite(target.X) || !float.IsFinite(target.Y) || !float.IsFinite(target.Z))
            throw new ArgumentOutOfRangeException(nameof(target), target, "The target is not a finite point.");

        if (!float.IsFinite(headingDegrees))
            throw new ArgumentOutOfRangeException(nameof(headingDegrees), headingDegrees, "The heading is not a finite angle.");

        if (!(pitchDegrees is >= -90.0f and <= 90.0f))
            throw new ArgumentOutOfRangeException(nameof(pitchDegrees), pitchDegrees, "The pitch is not from -90 to 90 degrees.");

        if (!(distance >= MinDistance && distance <= MaxDistance))
            throw new ArgumentOutOfRangeException(nameof(distance), distance, $"The distance is not from {MinDistance} to {MaxDistance} units.");

        if (!(fieldOfViewDegrees is >= MinFieldOfViewDegrees and <= MaxFieldOfViewDegrees))
            throw new ArgumentOutOfRangeException(nameof(fieldOfViewDegrees), fieldOfViewDegrees, $"The field of view is not from {MinFieldOfViewDegrees} to {MaxFieldOfViewDegrees} degrees.");

        float heading = headingDegrees % 360.0f;

        return new LookCamera(target, heading < 0.0f ? heading + 360.0f : heading, pitchDegrees, distance, fieldOfViewDegrees);
    }

    /// <summary>Makes the camera of the renderer: an orbit camera of the editor with the same target, angles and distance.</summary>
    /// <returns>A new camera, which belongs to the caller.</returns>
    public ArcBallCamera ToCamera()
    {
        float halfTurn = MathF.PI * 0.5f;

        return new ArcBallCamera(Target, ToRadians(PitchDegrees), ToRadians(HeadingDegrees) + MathF.PI, -halfTurn, halfTurn, Distance, MinDistance, MaxDistance, ToRadians(FieldOfViewDegrees));
    }

    /// <summary>Gets the matrix that takes world points to the picture, as the editor projects its view.</summary>
    /// <param name="width">The width of the picture, in pixels.</param>
    /// <param name="height">The height of the picture, in pixels.</param>
    /// <returns>The view and projection matrix.</returns>
    public Matrix4x4 GetViewProjection(int width, int height)
        => ToCamera().GetViewProjectionMatrix(width, height);

    /// <summary>
    /// Finds the room that a look from this camera starts from: the room whose open space holds the camera, else the room whose open space holds the target, as
    /// <c>space.at</c> finds it (walls, diagonal halves and wall portals taken into account, flip rooms left out).
    /// </summary>
    /// <param name="level">The level.</param>
    /// <returns>The room, or <see langword="null"/> when neither point is in the open space of a room.</returns>
    public Room? FindStartRoom(Level level)
    {
        var space = new LevelSpace(level);

        return OpenRoomAt(space, Position) ?? OpenRoomAt(space, Target);
    }

    /// <summary>Gets the distance that a look at a bare point is taken from by default: the distance of a focus on an object, in world units.</summary>
    public static float PointDistance
        => ViewFocus.ObjectDistanceInSectors * Level.SectorSizeUnit;

    // The room whose open space holds a point, or null when the point is in a wall, under a floor, over a ceiling or over no room.
    private static Room? OpenRoomAt(LevelSpace space, Vector3 point)
    {
        PointProbe probe = space.Probe(point);

        return probe.Place == PointPlace.Open ? probe.Cell?.Room : null;
    }

    private static float ToRadians(float degrees)
        => degrees * (MathF.PI / 180.0f);

    private static float ToDegrees(float radians)
        => radians * (180.0f / MathF.PI);
}
