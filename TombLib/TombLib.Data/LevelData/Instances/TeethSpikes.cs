#nullable enable

using System;
using System.Numerics;

namespace TombLib.LevelData;

/// <summary>
/// How the classic games place teeth spikes by their OCB when the level starts. The spikes of the model point up. Its lowest three bits are the direction, in steps of 45 degrees, and the next bit is
/// the axis around which they turn.
/// </summary>
/// <param name="Angle">The angle in degrees, as the game counts it: about Z, or about X for <paramref name="TurnsAboutX"/>.</param>
/// <param name="TurnsAboutX">Whether the spikes turn about X. The rotation of the object about Y then has no effect.</param>
/// <param name="Offset">How far the spikes stand from the position of the object: at the edge of its sector, or a sector above it.</param>
internal readonly record struct TeethSpikes(float Angle, bool TurnsAboutX, Vector3 Offset)
{
    private const int DirectionMask = 7;
    private const int AxisFlag = 8;

    private static readonly float[] s_angles = [180.0f, 225.0f, 270.0f, 315.0f, 0.0f, 45.0f, 90.0f, 135.0f];
    private static readonly float[] s_heights = [1024.0f, 0.0f, 512.0f, 0.0f, 0.0f, 0.0f, 512.0f, 0.0f];
    private static readonly float[] s_sideOffsets = [0.0f, 0.0f, 512.0f, 0.0f, 0.0f, 0.0f, -512.0f, 0.0f];

    /// <summary>Reads the OCB of teeth spikes.</summary>
    /// <param name="ocb">The OCB.</param>
    /// <returns>The place and the direction of the spikes.</returns>
    public static TeethSpikes FromOcb(short ocb)
    {
        int direction = ocb & DirectionMask;
        bool turnsAboutX = (ocb & AxisFlag) != 0;
        float height = s_heights[direction];
        float side = s_sideOffsets[direction];

        return new TeethSpikes(s_angles[direction], turnsAboutX, turnsAboutX ? new Vector3(0.0f, height, -side) : new Vector3(side, height, 0.0f));
    }

    /// <summary>Gets the rotation of the spikes in the game.</summary>
    /// <param name="rotationY">The rotation of the object about Y in radians.</param>
    /// <returns>The rotation.</returns>
    public Matrix4x4 GetRotation(float rotationY)
    {
        // Y points down in the games and up in the editor, so the angles about the other axes have the opposite sign here.
        float angle = -Angle * MathF.PI / 180.0f;

        return TurnsAboutX
            ? Matrix4x4.CreateRotationY(MathF.PI / 2.0f) * Matrix4x4.CreateRotationX(angle)
            : Matrix4x4.CreateRotationY(rotationY) * Matrix4x4.CreateRotationZ(angle);
    }

    /// <summary>Gets the rotation with which the game finds the point of the spikes that the lights reach. It turns them about the same axes as <see cref="GetRotation"/>, but in the other order.</summary>
    /// <param name="rotationY">The rotation of the object about Y in radians.</param>
    /// <returns>The rotation.</returns>
    public Matrix4x4 GetRotationForLight(float rotationY)
    {
        float angle = -Angle * MathF.PI / 180.0f;

        return TurnsAboutX
            ? Matrix4x4.CreateRotationX(angle) * Matrix4x4.CreateRotationY(MathF.PI / 2.0f)
            : Matrix4x4.CreateRotationZ(angle) * Matrix4x4.CreateRotationY(rotationY);
    }
}
