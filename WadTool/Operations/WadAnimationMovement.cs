#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>The movement of an animation as a list of numbers: its velocities, then the position changes and the jumps of its commands. A resize multiplies each by the factor of its direction.</summary>
internal static class WadAnimationMovement
{
    private const int VelocityCount = 4;

    /// <summary>Gets the numbers.</summary>
    /// <param name="animation">The animation.</param>
    /// <returns>The numbers.</returns>
    public static float[] Get(WadAnimation animation)
    {
        List<float> numbers = [animation.StartVelocity, animation.EndVelocity, animation.StartLateralVelocity, animation.EndLateralVelocity];

        foreach (var command in animation.AnimCommands)
        {
            if (command.PositionBased)
                numbers.AddRange([command.Parameter1, command.Parameter2, command.Parameter3]);
            else if (command.VelocityBased)
                numbers.AddRange([command.Parameter1, command.Parameter2]);
        }

        return [.. numbers];
    }

    /// <summary>Gets the factor of each number: the velocities go forward and sideways, and a jump goes forward and up.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="factors">The factors along X, Y and Z.</param>
    /// <returns>A factor for every number of <see cref="Get"/>.</returns>
    public static float[] GetFactors(WadAnimation animation, Vector3 factors)
    {
        List<float> numbers = [factors.Z, factors.Z, factors.X, factors.X];

        foreach (var command in animation.AnimCommands)
        {
            if (command.PositionBased)
                numbers.AddRange([factors.X, factors.Y, factors.Z]);
            else if (command.VelocityBased)
                numbers.AddRange([factors.Z, factors.Y]);
        }

        return [.. numbers];
    }

    /// <summary>Gives an animation a movement.</summary>
    /// <param name="animation">The animation, which changes.</param>
    /// <param name="original">The numbers of <see cref="Get"/> before the factors.</param>
    /// <param name="limits">The factors and what they must not pass.</param>
    /// <exception cref="ArgumentException">A number gets too large.</exception>
    public static void Set(WadAnimation animation, float[] original, WadResizeLimits limits)
    {
        float[] factors = GetFactors(animation, limits.Factors);
        int index = VelocityCount;

        limits.Require(new Vector3(original[2], 0.0f, original[0]), "start velocity of \"" + animation.Name + "\"");
        limits.Require(new Vector3(original[3], 0.0f, original[1]), "end velocity of \"" + animation.Name + "\"");

        animation.StartVelocity = original[0] * factors[0];
        animation.EndVelocity = original[1] * factors[1];
        animation.StartLateralVelocity = original[2] * factors[2];
        animation.EndLateralVelocity = original[3] * factors[3];

        foreach (var command in animation.AnimCommands)
        {
            if (command.PositionBased)
            {
                limits.Require(new Vector3(original[index], original[index + 1], original[index + 2]), "command \"" + command + "\"");
                command.Parameter1 = Next();
                command.Parameter2 = Next();
                command.Parameter3 = Next();
            }
            else if (command.VelocityBased)
            {
                limits.Require(new Vector3(0.0f, original[index + 1], original[index]), "command \"" + command + "\"");
                command.Parameter1 = Next();
                command.Parameter2 = Next();
            }
        }

        // The commands hold whole numbers.
        short Next()
        {
            float number = MathF.Round(original[index] * factors[index]);
            index++;

            return (short)Math.Clamp(number, short.MinValue, short.MaxValue);
        }
    }
}
