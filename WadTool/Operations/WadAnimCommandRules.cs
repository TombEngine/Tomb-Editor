#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>
/// What the animation command editor offers for a game version (the types, the conditions of a sound and of an effect, the ranges of the numbers), and the edit of the commands of an
/// animation that the animation commands editor makes, without the editor.
/// </summary>
internal static class WadAnimCommandRules
{
    /// <summary>The smallest value of a position or a jump velocity.</summary>
    public const int MinimumValue = short.MinValue;

    /// <summary>The largest value of a number of a command.</summary>
    public const int MaximumValue = short.MaxValue;

    /// <summary>Gets the types of command that a game version has.</summary>
    /// <param name="version">The game version of the wad.</param>
    /// <returns>The types, in the order of the editor.</returns>
    public static IReadOnlyList<WadAnimCommandType> Types(TRVersion.Game version)
        => [.. Enum.GetValues<WadAnimCommandType>().Where(type => version == TRVersion.Game.TombEngine || type < WadAnimCommandType.DisableInterpolation)];

    /// <summary>Gets the environments in which a sound of a game version can play.</summary>
    /// <param name="version">The game version of the wad.</param>
    /// <returns>The environments; quicksand and underwater are only for TombEngine.</returns>
    public static IReadOnlyList<WadSoundEnvironmentType> SoundConditions(TRVersion.Game version)
        => [.. Enum.GetValues<WadSoundEnvironmentType>().Where(condition => version == TRVersion.Game.TombEngine || condition <= WadSoundEnvironmentType.Water)];

    /// <summary>Gets whether an effect of a game version can be tied to a foot.</summary>
    /// <param name="version">The game version of the wad.</param>
    /// <returns><see langword="false"/> for TombEngine, whose effects always play.</returns>
    public static bool HasFootConditions(TRVersion.Game version)
        => version != TRVersion.Game.TombEngine;

    /// <summary>Makes a copy of a moveable whose animation has other commands.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="commands">The new commands, which replace all commands of the animation, in their order.</param>
    /// <param name="version">The game version of the wad.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing would change.</returns>
    /// <exception cref="ArgumentException">The index is not valid, or a command is not one that the editor can make for the game version.</exception>
    public static WadMoveable? WithCommands(WadMoveable moveable, int index, IReadOnlyList<WadAnimCommand> commands, TRVersion.Game version)
    {
        WadAnimationEdits.RequireIndex(moveable, index);

        for (int i = 0; i < commands.Count; i++)
            Validate(commands[i], i, version);

        var original = moveable.Animations[index];

        if (original.AnimCommands.Count == commands.Count && original.AnimCommands.Select((command, i) => Same(command, commands[i])).All(static same => same))
            return null;

        var animation = WadAnimationEdits.Clone(original);
        animation.AnimCommands.Clear();
        animation.AnimCommands.AddRange(commands.Select(static command => command.Clone()));

        var copy = WadObjectEdits.CopyMoveable(moveable);
        copy.Animations[index] = animation;

        return copy;
    }

    private static void Validate(WadAnimCommand command, int number, TRVersion.Game version)
    {
        string where = "Command " + number + ": ";

        if (!Types(version).Contains(command.Type))
            throw new ArgumentException(where + "a wad of " + version + " has no command " + command.Type + ".");

        switch (command.Type)
        {
            case WadAnimCommandType.PlaySound:
                RequireFrame(where, command.Parameter1);
                RequireRange(where, "sound id", command.Parameter2, 0);

                if (!SoundConditions(version).Contains((WadSoundEnvironmentType)command.Parameter3))
                    throw new ArgumentException(where + "a wad of " + version + " plays a sound only in " + string.Join(", ", SoundConditions(version)) + ".");

                break;

            case WadAnimCommandType.FlipEffect:
                RequireFrame(where, command.Parameter1);

                if (!Enum.IsDefined((WadFootstepFlipeffectCondition)command.Parameter3))
                    throw new ArgumentException(where + "the condition of an effect is one of " + string.Join(", ", Enum.GetValues<WadFootstepFlipeffectCondition>()) + ".");

                if (!HasFootConditions(version) && command.Parameter3 != (short)WadFootstepFlipeffectCondition.Always)
                    throw new ArgumentException(where + "an effect of a wad of TombEngine always plays; it has no foot condition.");

                break;

            case WadAnimCommandType.DisableInterpolation:
                RequireFrame(where, command.Parameter1);
                break;
        }
    }

    private static void RequireFrame(string where, short frame)
        => RequireRange(where, "frame", frame, 0);

    private static void RequireRange(string where, string what, short value, int minimum)
    {
        if (value < minimum)
            throw new ArgumentException(where + "the " + what + " is from " + minimum + " to " + MaximumValue + ", not " + value + ".");
    }

    private static bool Same(WadAnimCommand first, WadAnimCommand second)
        => first.Type == second.Type && first.Parameter1 == second.Parameter1 && first.Parameter2 == second.Parameter2 && first.Parameter3 == second.Parameter3;
}
