using System;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.FlybyCameras;

/// <summary>The properties of a flyby camera that its dialog edits.</summary>
public readonly record struct FlybyCameraValues(ushort Sequence, ushort Number, short Timer, ushort Flags, float Speed, float Fov, float Roll, float RotationX, float RotationY,
    DofMode DofMode, float DofDistance, float DofRange, float DofStrength)
{
    private const float Tolerance = 0.0001f;

    // The number boxes hold decimal numbers, which take seven digits of a float.
    private const float RelativeTolerance = 0.000001f;

    /// <summary>Reads the values of a camera.</summary>
    /// <param name="camera">The camera.</param>
    public static FlybyCameraValues Of(FlybyCameraInstance camera)
        => new(camera.Sequence, camera.Number, camera.Timer, camera.Flags, camera.Speed, camera.Fov, camera.Roll, camera.RotationX, camera.RotationY,
            camera.DofMode, camera.DofDistance, camera.DofRange, camera.DofStrength);

    /// <summary>Writes the values to a camera, which brings them into its ranges.</summary>
    /// <param name="camera">The camera.</param>
    public void ApplyTo(FlybyCameraInstance camera)
    {
        camera.Sequence = Sequence;
        camera.Number = Number;
        camera.Timer = Timer;
        camera.Flags = Flags;
        camera.Speed = Speed;
        camera.Fov = Fov;
        camera.Roll = Roll;
        camera.RotationX = RotationX;
        camera.RotationY = RotationY;
        camera.DofMode = DofMode;
        camera.DofDistance = DofDistance;
        camera.DofRange = DofRange;
        camera.DofStrength = DofStrength;
    }

    /// <summary>Tells whether the values are the same but for what a number box rounds away.</summary>
    /// <param name="other">The other values.</param>
    public bool Matches(FlybyCameraValues other)
        => Sequence == other.Sequence
            && Number == other.Number
            && Timer == other.Timer
            && Flags == other.Flags
            && DofMode == other.DofMode
            && AreClose(Speed, other.Speed)
            && AreClose(Fov, other.Fov)
            && AreSameTurn(Roll, other.Roll)
            && AreClose(RotationX, other.RotationX)
            && AreSameTurn(RotationY, other.RotationY)
            && AreClose(DofDistance, other.DofDistance)
            && AreClose(DofRange, other.DofRange)
            && AreClose(DofStrength, other.DofStrength);

    private static bool AreClose(float first, float second)
        => MathC.WithinEpsilon(first, second, Math.Max(Tolerance, Math.Abs(first) * RelativeTolerance));

    // An angle just below a full turn rounds to 0.
    private static bool AreSameTurn(float first, float second)
        => AreClose(first, second) || AreClose(Math.Abs(first - second), 360.0f);
}
