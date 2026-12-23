#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Types;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using WadTool.Operations;

namespace WadTool.Commands;

/// <summary>
/// Turns the state changes and the animation commands of the arguments into those of the wad, and describes those of an animation: the parts of <c>animation.get</c>,
/// <c>animation.setStateChanges</c> and <c>animation.setCommands</c>. The names of the types and the conditions are the camel case names of their values.
/// </summary>
internal static class WadAnimationDetails
{
    /// <summary>Describes an animation with its state changes and commands.</summary>
    /// <param name="wad">The wad of the moveable.</param>
    /// <param name="area">The wad, by name.</param>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="reference">The reference level, whose sound catalogs the sounds of the animation are looked up in, or <see langword="null"/> when none is loaded.</param>
    /// <returns>The answer.</returns>
    public static AnimationDetails Describe(Wad2 wad, WadArea area, WadMoveable moveable, int index, Level? reference)
    {
        WadAnimationEdits.RequireIndex(moveable, index);

        var animation = moveable.Animations[index];
        bool hasBlending = EngineSpec.OfOrUnknown(wad.GameVersion).Wads.HasAnimationBlending;

        return new AnimationDetails(
            WadAnswers.NameOf(area),
            WadObjectIdArgument.From(moveable.Id),
            WadAnimationEdits.Fingerprint(moveable),
            WadAnswers.DescribeAnimation(wad, moveable, index),
            [.. animation.StateChanges.SelectMany(change => change.Dispatches.Select(dispatch => DescribeDispatch(wad, moveable, change.StateId, dispatch, hasBlending)))],
            [.. animation.AnimCommands.Select(static (command, position) => DescribeCommand(command, position))],
            WarnAboutSounds(animation, reference));
    }

    // The ids are those of the level that the wad goes into, which the reference level stands for. One without a loaded catalog knows no sound, so it says nothing about them.
    private static IReadOnlyList<string> WarnAboutSounds(WadAnimation animation, Level? reference)
    {
        if (reference is null || !reference.Settings.SoundCatalogs.Any(static catalog => catalog is { LoadException: null, Sounds: not null }))
            return [];

        var known = reference.Settings.GlobalSoundMap.Select(static sound => sound.Id).ToHashSet();

        return [.. animation.AnimCommands
            .Select(static (command, position) => DescribeCommand(command, position))
            .Where(command => command.SoundId is { } sound && !known.Contains(sound))
            .Select(static command => "Command " + command.Index + " plays the sound " + command.SoundId + ", which no sound catalog of the reference level holds; reference.sounds lists the sounds that it has.")];
    }

    /// <summary>Reads the state changes of the arguments.</summary>
    /// <param name="rows">The state changes.</param>
    /// <returns>The rows of the state changes editor.</returns>
    /// <exception cref="ArgumentException">A row is missing, or a handle of a blend curve is not a finite number.</exception>
    public static IReadOnlyList<DispatchValues> ToRows(IReadOnlyList<StateChangeArgument>? rows)
        => [.. WadAnswers.Required(rows, "stateChanges").Select(static row => ToRow(WadAnswers.Required(row, "stateChanges")))];

    /// <summary>Reads the animation commands of the arguments.</summary>
    /// <param name="commands">The commands.</param>
    /// <returns>The commands of the wad.</returns>
    /// <exception cref="ArgumentException">A type or a condition has no such name, a command has a field that its type does not take, or a number does not fit.</exception>
    public static IReadOnlyList<WadAnimCommand> ToCommands(IReadOnlyList<AnimCommandArgument>? commands)
        => [.. WadAnswers.Required(commands, "commands").Select(static (command, position) => ToCommand(WadAnswers.Required(command, "commands"), position))];

    private static DispatchValues ToRow(StateChangeArgument row)
    {
        BezierCurve2? curve = null;

        if (row.BlendCurve is { } handles)
        {
            if (!float.IsFinite(handles.StartHandleX) || !float.IsFinite(handles.StartHandleY) || !float.IsFinite(handles.EndHandleX) || !float.IsFinite(handles.EndHandleY))
                throw new ArgumentException("The handles of a blend curve must be finite numbers.");

            curve = new BezierCurve2(Vector2.Zero, Vector2.One, new Vector2(handles.StartHandleX, handles.StartHandleY), new Vector2(handles.EndHandleX, handles.EndHandleY));
        }

        return new DispatchValues(row.StateId, row.LowFrame, row.HighFrame, row.NextAnimation, row.NextLowFrame, row.NextHighFrame, row.BlendFrames, curve);
    }

    private static WadAnimCommand ToCommand(AnimCommandArgument argument, int position)
    {
        string where = "Command " + position + ": ";
        var type = CommandNames.Parse<WadAnimCommandType>(WadAnswers.Required(argument.Type, "type"), "type", where);
        var command = new WadAnimCommand { Type = type };

        // The numbers that the type takes, in the order of its parameters.
        (string Name, int? Value, int Minimum)[] fields = type switch
        {
            WadAnimCommandType.SetPosition => [("x", argument.X, WadAnimCommandRules.MinimumValue), ("y", argument.Y, WadAnimCommandRules.MinimumValue), ("z", argument.Z, WadAnimCommandRules.MinimumValue)],
            WadAnimCommandType.SetJumpDistance => [("horizontal", argument.Horizontal, WadAnimCommandRules.MinimumValue), ("vertical", argument.Vertical, WadAnimCommandRules.MinimumValue)],
            WadAnimCommandType.PlaySound => [("frame", argument.Frame, 0), ("soundId", argument.SoundId, 0)],
            WadAnimCommandType.FlipEffect => [("frame", argument.Frame, 0), ("effect", argument.Effect, WadAnimCommandRules.MinimumValue)],
            WadAnimCommandType.DisableInterpolation => [("frame", argument.Frame, 0)],
            _ => []
        };

        bool takesCondition = type is WadAnimCommandType.PlaySound or WadAnimCommandType.FlipEffect;
        var given = new (string Name, object? Value)[]
        {
            ("frame", argument.Frame), ("x", argument.X), ("y", argument.Y), ("z", argument.Z), ("horizontal", argument.Horizontal), ("vertical", argument.Vertical),
            ("soundId", argument.SoundId), ("effect", argument.Effect), ("condition", argument.Condition)
        };

        var extra = given
            .Where(field => field.Value is not null && !fields.Any(taken => taken.Name == field.Name) && !(takesCondition && field.Name == "condition"))
            .Select(static field => field.Name)
            .ToList();

        if (extra.Count > 0)
            throw new ArgumentException(where + "a command " + CommandNames.CamelName(type) + " does not take " + string.Join(", ", extra) + ".");

        var values = fields.Select(field => ToShort(where, field.Name, field.Value ?? 0, field.Minimum)).ToArray();

        command.Parameter1 = values.ElementAtOrDefault(0);
        command.Parameter2 = values.ElementAtOrDefault(1);
        command.Parameter3 = values.ElementAtOrDefault(2);

        if (type == WadAnimCommandType.PlaySound)
            command.Parameter3 = (short)(argument.Condition is null ? WadSoundEnvironmentType.Always : CommandNames.Parse<WadSoundEnvironmentType>(argument.Condition, "condition of a sound", where));
        else if (type == WadAnimCommandType.FlipEffect)
            command.Parameter3 = (short)(argument.Condition is null ? WadFootstepFlipeffectCondition.Always : CommandNames.Parse<WadFootstepFlipeffectCondition>(argument.Condition, "condition of an effect", where));

        return command;
    }

    private static short ToShort(string where, string name, int value, int minimum)
    {
        if (value < minimum || value > WadAnimCommandRules.MaximumValue)
            throw new ArgumentException(where + name + " is from " + minimum + " to " + WadAnimCommandRules.MaximumValue + ", not " + value + ".");

        return (short)value;
    }

    private static StateChangeInfo DescribeDispatch(Wad2 wad, WadMoveable moveable, ushort stateId, WadAnimDispatch dispatch, bool hasBlending)
    {
        var curve = dispatch.BlendCurve;

        return new StateChangeInfo(
            stateId,
            TrCatalog.GetStateName(wad.GameVersion, moveable.Id.TypeId, stateId),
            dispatch.InFrame,
            dispatch.OutFrame,
            dispatch.NextAnimation,
            dispatch.NextLowFrame,
            hasBlending ? dispatch.NextHighFrame : null,
            hasBlending ? dispatch.BlendFrames : null,
            hasBlending ? new BlendCurveValue(curve.StartHandle.X, curve.StartHandle.Y, curve.EndHandle.X, curve.EndHandle.Y) : null);
    }

    private static AnimCommandInfo DescribeCommand(WadAnimCommand command, int position)
    {
        int first = command.Parameter1;
        int second = command.Parameter2;
        int third = command.Parameter3;
        string type = CommandNames.CamelName(command.Type);
        string description = command.ToString();

        return command.Type switch
        {
            WadAnimCommandType.SetPosition => new(position, type, description, null, first, second, third, null, null, null, null, null),
            WadAnimCommandType.SetJumpDistance => new(position, type, description, null, null, null, null, first, second, null, null, null),
            WadAnimCommandType.PlaySound => new(position, type, description, first, null, null, null, null, null, second, null, CommandNames.CamelName((WadSoundEnvironmentType)third)),
            WadAnimCommandType.FlipEffect => new(position, type, description, first, null, null, null, null, null, null, second, CommandNames.CamelName((WadFootstepFlipeffectCondition)third)),
            WadAnimCommandType.DisableInterpolation => new(position, type, description, first, null, null, null, null, null, null, null, null),
            _ => new(position, type, description, null, null, null, null, null, null, null, null, null)
        };
    }
}
