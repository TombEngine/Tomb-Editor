#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Types;
using TombLib.Wad;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Makes animations of a wad from the records of extensions, with the limits of the fields of the animation editor. What an animation has already can stay, whatever it is.
/// </summary>
/// <param name="boneCount">The number of the bones of the moveable.</param>
/// <param name="version">The game version of the wad, which has only some of the commands.</param>
/// <param name="present">The animations that the moveable has, whose commands any of its animations can have.</param>
internal sealed class AnimationWriter(int boneCount, TRVersion.Game version, IReadOnlyList<WadAnimation> present)
{
    private const int MaxFrameRate = 255;
    private const int MaxState = ushort.MaxValue - 1;

    // The flags that the editor has a field for.
    private const RootMotion KnownMotion = RootMotion.MoveX | RootMotion.MoveY | RootMotion.MoveZ | RootMotion.TurnX | RootMotion.TurnY | RootMotion.TurnZ;

    // An old command can have values that its type does not use.
    private readonly Lazy<Dictionary<AnimationCommand, WadAnimCommand>> _presentCommands = new(() => Read(present.SelectMany(static animation => animation.AnimCommands)));

    /// <summary>Makes an animation.</summary>
    /// <param name="data">The record.</param>
    /// <param name="old">The animation whose place it takes, or <see langword="null"/> for a new one.</param>
    /// <returns>The animation, which shares nothing with the old one.</returns>
    /// <exception cref="UnfitValueException">A value does not fit.</exception>
    public WadAnimation Create(MoveableAnimation data, WadAnimation? old)
    {
        const int Maximum = WadAnimationEdits.MaxEndFrame;

        var animation = new WadAnimation
        {
            Name = data.Name ?? string.Empty,
            FrameRate = (byte)WadValues.Require(data.FrameRate, 1, MaxFrameRate, nameof(data.FrameRate), old?.FrameRate),
            StateId = (ushort)WadValues.Require(data.State, 0, MaxState, nameof(data.State), old?.StateId),
            NextAnimation = (ushort)WadValues.Require(data.NextAnimation, 0, Maximum, nameof(data.NextAnimation), old?.NextAnimation),
            NextFrame = (ushort)WadValues.Require(data.NextFrame, 0, Maximum, nameof(data.NextFrame), old?.NextFrame),
            StartVelocity = WadValues.RequireFinite(data.StartSpeed, nameof(data.StartSpeed)),
            EndVelocity = WadValues.RequireFinite(data.EndSpeed, nameof(data.EndSpeed)),
            StartLateralVelocity = WadValues.RequireFinite(data.StartSideSpeed, nameof(data.StartSideSpeed)),
            EndLateralVelocity = WadValues.RequireFinite(data.EndSideSpeed, nameof(data.EndSideSpeed)),
            BlendFrameCount = (ushort)WadValues.Require(data.BlendFrames, 0, Maximum, nameof(data.BlendFrames), old?.BlendFrameCount),
            BlendCurve = CreateCurve(data.Blending),
            RootMotion = new WadAnimRootMotionSettings { Flags = GetMotion(data.RootMotion, old) }
        };

        animation.KeyFrames.AddRange(CreateKeyFrames(data.Frames, old));
        animation.StateChanges.AddRange(CreateStateChanges(data.StateChanges, old));
        animation.AnimCommands.AddRange(CreateCommands(data.Commands, old));

        animation.EndFrame = data.EndFrame is { } endFrame
            ? (ushort)WadValues.Require(endFrame, 0, Maximum, nameof(data.EndFrame), old?.EndFrame)
            : (ushort)Math.Clamp(animation.GetRealNumberOfFrames() - 1, 0, Maximum);

        return animation;
    }

    /// <summary>Makes key frames.</summary>
    /// <param name="frames">The records.</param>
    /// <param name="old">The animation that they are for, or <see langword="null"/> for a new one.</param>
    /// <returns>The key frames.</returns>
    /// <exception cref="UnfitValueException">A value does not fit.</exception>
    public IEnumerable<WadKeyFrame> CreateKeyFrames(IReadOnlyList<MoveableFrame> frames, WadAnimation? old)
        => frames.Select(frame => CreateKeyFrame(frame, old));

    private static WadAnimRootMotionFlags GetMotion(RootMotion motion, WadAnimation? old)
    {
        var flags = (WadAnimRootMotionFlags)motion;

        return (motion & ~KnownMotion) == 0 || flags == old?.RootMotion.Flags ? flags : throw new UnfitValueException(nameof(MoveableAnimation.RootMotion), (int)motion);
    }

    private static BezierCurve2 CreateCurve(BlendCurve curve) => new(
        WadValues.RequireFinite(curve.Start, nameof(curve.Start)),
        WadValues.RequireFinite(curve.End, nameof(curve.End)),
        WadValues.RequireFinite(curve.StartHandle, nameof(curve.StartHandle)),
        WadValues.RequireFinite(curve.EndHandle, nameof(curve.EndHandle)));

    private static IEnumerable<WadStateChange> CreateStateChanges(IReadOnlyList<AnimationStateChange> changes, WadAnimation? old)
    {
        IReadOnlyList<AnimationStateChange> known = old is null ? [] : WadObjectReader.Read(old.StateChanges);

        // The editor puts the ones of a state together, which would change the file of an animation that keeps them.
        return old is not null && changes.SequenceEqual(known)
            ? old.StateChanges.Select(static change => change.Clone())
            : WadStateChangeEdits.Group(changes.Select(change => (change.State, CreateDispatch(change, known.Contains(change)))));
    }

    private static WadAnimDispatch CreateDispatch(AnimationStateChange change, bool isKnown)
    {
        _ = Require(change.State, nameof(change.State));

        return new WadAnimDispatch
        {
            InFrame = Require(change.FirstFrame, nameof(change.FirstFrame)),
            OutFrame = Require(change.LastFrame, nameof(change.LastFrame)),
            NextAnimation = Require(change.NextAnimation, nameof(change.NextAnimation)),
            NextLowFrame = Require(change.NextFrame, nameof(change.NextFrame)),
            NextHighFrame = Require(change.NextLastFrame ?? change.NextFrame, nameof(change.NextLastFrame)),
            BlendFrames = Require(change.BlendFrames, nameof(change.BlendFrames)),
            BlendCurve = CreateCurve(change.Blending)
        };

        ushort Require(int value, string name)
            => (ushort)(isKnown ? value : WadValues.Require(value, 0, WadStateChangeLimits.Maximum, name));
    }

    private WadKeyFrame CreateKeyFrame(MoveableFrame frame, WadAnimation? old)
    {
        // A key frame that was made for a smaller skeleton has fewer rotations, and it can stay so.
        if (frame.Rotations.Count != boneCount && old?.KeyFrames.Any(keyFrame => keyFrame.Angles.Count == frame.Rotations.Count) != true)
            throw new UnfitValueException(nameof(frame.Rotations) + "." + nameof(frame.Rotations.Count), frame.Rotations.Count);

        var keyFrame = new WadKeyFrame
        {
            Offset = WadValues.RequireFinite(frame.Position, nameof(frame.Position)),
            BoundingBox = WadValues.CreateBox(frame.CollisionBox, nameof(frame.CollisionBox))
        };

        keyFrame.Angles.AddRange(frame.Rotations.Select(static rotation => new WadKeyFrameRotation { Rotations = WadValues.RequireFinite(rotation, nameof(MoveableFrame.Rotations)) }));

        return keyFrame;
    }

    private IEnumerable<WadAnimCommand> CreateCommands(IReadOnlyList<AnimationCommand> commands, WadAnimation? old)
    {
        Dictionary<AnimationCommand, WadAnimCommand> known = Read(old?.AnimCommands ?? []);

        return commands.Select(command => known.TryGetValue(command, out WadAnimCommand? same) || _presentCommands.Value.TryGetValue(command, out same) ? same.Clone() : CreateCommand(command));
    }

    private static Dictionary<AnimationCommand, WadAnimCommand> Read(IEnumerable<WadAnimCommand> commands)
    {
        var known = new Dictionary<AnimationCommand, WadAnimCommand>();

        foreach (WadAnimCommand command in commands)
            _ = known.TryAdd(WadObjectReader.Read(command), command);

        return known;
    }

    private WadAnimCommand CreateCommand(AnimationCommand command)
    {
        WadAnimCommand created = command switch
        {
            MoveCommand move => Create(WadAnimCommandType.SetPosition, Require(move.X, nameof(move.X)), Require(move.Y, nameof(move.Y)), Require(move.Z, nameof(move.Z))),
            JumpCommand jump => Create(WadAnimCommandType.SetJumpDistance, Require(jump.Horizontal, nameof(jump.Horizontal)), Require(jump.Vertical, nameof(jump.Vertical))),
            FreeHandsCommand => Create(WadAnimCommandType.EmptyHands),
            KillCommand => Create(WadAnimCommandType.KillEntity),
            SoundCommand sound => Create(WadAnimCommandType.PlaySound, RequirePositive(sound.Frame, nameof(sound.Frame)), RequirePositive(sound.Sound, nameof(sound.Sound)), (short)sound.Surroundings),
            EffectCommand effect => Create(WadAnimCommandType.FlipEffect, RequirePositive(effect.Frame, nameof(effect.Frame)), RequirePositive(effect.Effect, nameof(effect.Effect)), (short)effect.Foot),
            JumpToFrameCommand jump => Create(WadAnimCommandType.DisableInterpolation, RequirePositive(jump.Frame, nameof(jump.Frame))),
            _ => throw new UnfitValueException(nameof(MoveableAnimation.Commands), command)
        };

        if (!WadAnimCommandRules.Types(version).Contains(created.Type))
            throw new UnfitValueException(nameof(MoveableAnimation.Commands), command);

        if (command is SoundCommand { Surroundings: var surroundings } && !WadAnimCommandRules.SoundConditions(version).Contains((WadSoundEnvironmentType)surroundings))
            throw new UnfitValueException(nameof(SoundCommand.Surroundings), surroundings);

        if (command is EffectCommand { Foot: not EffectFoot.Any and var foot } && !(Enum.IsDefined(foot) && WadAnimCommandRules.HasFootConditions(version)))
            throw new UnfitValueException(nameof(EffectCommand.Foot), foot);

        return created;

        static WadAnimCommand Create(WadAnimCommandType type, short first = 0, short second = 0, short third = 0)
            => new() { Type = type, Parameter1 = first, Parameter2 = second, Parameter3 = third };

        static short Require(int value, string name)
            => (short)WadValues.Require(value, short.MinValue, short.MaxValue, name);

        static short RequirePositive(int value, string name)
            => (short)WadValues.Require(value, 0, short.MaxValue, name);
    }
}
