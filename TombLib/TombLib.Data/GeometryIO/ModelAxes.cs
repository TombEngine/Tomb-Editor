#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace TombLib.GeometryIO;

/// <summary>
/// Turns positions and rotations of a model from the space of the wads into the space of a 3D file and back, with the axes and the scale of the settings. A rotation follows the axes like a
/// position does, so a pose looks the same in both spaces; a mirrored axis also turns the direction of the rotations around.
/// </summary>
/// <param name="settings">The settings, of which the axes and the scale count.</param>
public sealed class ModelAxes(IOGeometrySettings settings)
{
    private bool IsMirrored
        => settings.SwapXY ^ settings.SwapXZ ^ settings.SwapYZ ^ settings.FlipX ^ settings.FlipY ^ settings.FlipZ;

    /// <summary>Corrects the animations of the 3D importer when the settings ask for it (<see cref="IOGeometrySettings.RotationsFollowAxes"/>).</summary>
    /// <param name="animations">The animations of the importer.</param>
    /// <param name="settings">The settings that the importer had.</param>
    /// <returns>The animations in the space of the wads.</returns>
    public static IReadOnlyList<IOAnimation> CorrectIfAsked(IReadOnlyList<IOAnimation> animations, IOGeometrySettings settings)
    {
        if (!settings.RotationsFollowAxes)
            return animations;

        var axes = new ModelAxes(settings);
        var corrected = new List<IOAnimation>();

        foreach (var animation in animations)
            corrected.Add(axes.Correct(animation));

        return corrected;
    }

    /// <summary>Turns a position of a wad into one of the file.</summary>
    /// <param name="position">The position, in world units.</param>
    /// <returns>The position in the units of the file.</returns>
    public Vector3 PositionToFile(Vector3 position)
        => Turn(position) / settings.Scale;

    /// <summary>Turns a direction, such as a normal, from the one space into the other.</summary>
    /// <param name="vector">The direction.</param>
    /// <returns>The direction with the other axes.</returns>
    public Vector3 Turn(Vector3 vector)
    {
        // The order of the importers and the exporters: first the swaps, then the mirrored axes.
        if (settings.SwapXY)
            vector = new Vector3(vector.Y, vector.X, vector.Z);

        if (settings.SwapXZ)
            vector = new Vector3(vector.Z, vector.Y, vector.X);

        if (settings.SwapYZ)
            vector = new Vector3(vector.X, vector.Z, vector.Y);

        return new Vector3(settings.FlipX ? -vector.X : vector.X, settings.FlipY ? -vector.Y : vector.Y, settings.FlipZ ? -vector.Z : vector.Z);
    }

    /// <summary>Turns a rotation from the one space into the other: with the settings of an export into the file, with those of an import into the wad.</summary>
    /// <param name="rotation">The rotation.</param>
    /// <returns>The rotation with the other axes.</returns>
    public Quaternion Turn(Quaternion rotation)
    {
        // The axis of a rotation keeps its direction under a turn of the space, and points the other way under a mirror.
        var axis = Turn(new Vector3(rotation.X, rotation.Y, rotation.Z)) * (IsMirrored ? -1.0f : 1.0f);

        return new Quaternion(axis, rotation.W);
    }

    /// <summary>
    /// Corrects an animation of the 3D importer, which reads every rotation as if the Y and Z axes of the file were swapped, whatever the settings say, and leaves the positions in the units of
    /// the file.
    /// </summary>
    /// <param name="animation">The animation of the importer, whose positions have the axes of the settings already.</param>
    /// <returns>The animation in the space of the wads.</returns>
    public IOAnimation Correct(IOAnimation animation)
    {
        var corrected = new IOAnimation(animation.Name, animation.NumNodes);

        foreach (var frame in animation.Frames)
        {
            var correctedFrame = new IOFrame { Offset = Round(frame.Offset * settings.Scale, 3) };

            foreach (var angles in frame.Angles)
                correctedFrame.Angles.Add(Round(ToAngles(Turn(ReadRotationOfFile(angles))), 4));

            corrected.Frames.Add(correctedFrame);
        }

        return corrected;
    }

    // The rotation of the file that the importer made its angles of.
    private static Quaternion ReadRotationOfFile(Vector3 angles)
    {
        var radians = angles * (MathF.PI / 180.0f);
        var read = Quaternion.CreateFromYawPitchRoll(radians.Y, radians.X, radians.Z);

        return new Quaternion(read.X, read.Z, read.Y, -read.W);
    }

    private static Vector3 ToAngles(Quaternion rotation)
        => MathC.NormalizeAngle(MathC.QuaternionToEuler(rotation) * (180.0f / MathF.PI));

    private static Vector3 Round(Vector3 value, int digits)
        => new((float)Math.Round(value.X, digits), (float)Math.Round(value.Y, digits), (float)Math.Round(value.Z, digits));
}
