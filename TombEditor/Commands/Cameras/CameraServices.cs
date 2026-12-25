#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Objects;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Flybys;
using TombLib.LevelData.Cameras;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombEditor.Commands.Cameras;

/// <summary>
/// The cores of the Cameras command group (see <see cref="ICameraServices"/>). The service holds no state: it reads the editor of the accessor when a method runs.
/// </summary>
/// <param name="editor">Gives the editor.</param>
/// <param name="objects">Finds the rooms and the objects that the arguments name.</param>
public sealed class CameraServices(EditorAccessor editor, IObjectServices objects) : ICameraServices
{
    private Editor Current
        => editor.Current;

    private Level Level
        => Current.Level;

    private TRVersion.Game Version
        => Level.Settings.GameVersion;

    /// <inheritdoc />
    public CameraResult EditCamera(EditCameraArguments arguments)
    {
        CameraInstance camera = objects.Resolve(arguments.Camera) as CameraInstance
            ?? throw new CommandInvalidArgumentsException("The object is no camera; objects.list with the kind camera gives the addresses of the cameras.");

        TRVersion.Game version = Version;
        CameraRules rules = Level.Settings.Engine.Cameras;
        var changed = new List<string>();

        if (arguments.Mode is { } mode)
        {
            if (!rules.Modes.Contains(mode))
                throw new CommandRefusedException($"A camera in {version} cannot be {EnumNames.Of(mode)}; locked cameras are from TR4 on and sniper cameras are TR5 only. The modes of {version}: {string.Join(", ", rules.Modes.Select(EnumNames.Of))}.", PopupType.Info);

            if (mode != camera.CameraMode)
                changed.Add("mode");
        }

        if (arguments.MoveTimer is { } moveTimer)
        {
            if (moveTimer < 0 || moveTimer > CameraRules.MaxMoveTimer)
                throw new CommandInvalidArgumentsException($"The move timer {moveTimer} is out of range; give from 0 to {CameraRules.MaxMoveTimer}.");

            if (!rules.HasMoveTimer)
                throw new CommandRefusedException($"{version} does not use the move timer of a camera.", PopupType.Info);

            if (moveTimer != camera.MoveTimer)
                changed.Add("moveTimer");
        }

        if (arguments.GlideOut is { } glideOut)
        {
            if (!rules.HasGlideOut)
                throw new CommandRefusedException($"Only {EngineNames.Where(static engine => engine.Cameras.HasGlideOut)} use the glide out of a camera; the level is {version}.", PopupType.Info);

            if (glideOut != camera.GlideOut)
                changed.Add("glideOut");
        }

        if (changed.Count > 0)
        {
            Editor current = Current;

            current.UndoManager.Push(new ObjectStateUndoInstance(current.UndoManager, camera, ObjectStateCaptures.Camera(camera)));

            camera.CameraMode = arguments.Mode ?? camera.CameraMode;
            camera.MoveTimer = arguments.MoveTimer is { } timer ? (byte)timer : camera.MoveTimer;
            camera.GlideOut = arguments.GlideOut ?? camera.GlideOut;

            current.ObjectChange(camera, ObjectChangeType.Change);
        }

        var notes = new List<string>();

        if (!rules.HasMoveTimer && camera.MoveTimer != 0)
            notes.Add($"{version} does not use the move timer {camera.MoveTimer}.");

        if (!rules.HasGlideOut && camera.GlideOut)
            notes.Add($"{version} does not use the glide out; only {EngineNames.Where(static engine => engine.Cameras.HasGlideOut)} do.");

        if (!rules.Modes.Contains(camera.CameraMode))
            notes.Add($"{version} has no {EnumNames.Of(camera.CameraMode)} cameras.");

        ObjectAddressBook.Entry entry = Find(camera);

        return new CameraResult(entry.Summary, entry.Fingerprint, new CameraDetails(camera.CameraMode, camera.MoveTimer, camera.GlideOut), rules.Modes, changed, notes);
    }

    /// <inheritdoc />
    public SinkResult EditSink(EditSinkArguments arguments)
    {
        SinkInstance sink = objects.Resolve(arguments.Sink) as SinkInstance
            ?? throw new CommandInvalidArgumentsException("The object is no sink; objects.list with the kind sink gives the addresses of the sinks.");

        // The sink window shows the stored strength plus one (SinkWindowViewModel).
        int maxShown = CameraRules.MaxSinkStrength + 1;

        if (arguments.Strength < 1 || arguments.Strength > maxShown)
            throw new CommandInvalidArgumentsException($"The strength {arguments.Strength} is out of range; give from 1 to {maxShown}.");

        short stored = (short)(arguments.Strength - 1);
        bool changed = stored != sink.Strength;

        if (changed)
        {
            Editor current = Current;

            // The property step of the editor already holds the strength of a sink.
            current.UndoManager.PushObjectPropertyChanged(sink);
            sink.Strength = stored;
            current.ObjectChange(sink, ObjectChangeType.Change);
        }

        ObjectAddressBook.Entry entry = Find(sink);

        return new SinkResult(entry.Summary, entry.Fingerprint, sink.Strength + 1, changed);
    }

    /// <inheritdoc />
    public FlybyListResult ListFlybys(FlybyListArguments arguments)
    {
        Level level = Level;
        var book = new ObjectAddressBook(level);
        IEnumerable<FlybySequence> sequences = FlybySequences.Of(level);

        if (arguments.Sequence is { } only)
        {
            CheckByte(only, "sequence");
            sequences = sequences.Where(sequence => sequence.Sequence == only);
        }

        FlybySequence[] all = [.. sequences];
        (IReadOnlyList<FlybySequence> page, int remaining) = AnswerPage.Take(all, arguments.Offset, arguments.Limit);

        var starters = new List<(int Sequence, TriggerEntry Entry)>();

        foreach (TriggerInstance trigger in level.ExistingRooms.SelectMany(static room => room.Triggers))
        {
            if (trigger.TargetType == TriggerTargetType.FlyByCamera && trigger.Target is TriggerParameterUshort { } target && book.Find(trigger) is { } entry)
                starters.Add((target.Key, ObjectDetailsReader.TriggerEntryOf(entry, level, book)));
        }

        FlybySequenceInfo[] infos = [.. page.Select(sequence => new FlybySequenceInfo(
            sequence.Sequence,
            [.. sequence.Cameras.Select(camera => Entry(camera, book))],
            sequence.DuplicateNumbers,
            sequence.MissingNumbers,
            [.. starters.Where(pair => pair.Sequence == sequence.Sequence).Select(static pair => pair.Entry)]))];

        FlybyListResult result = new(Version, level.Settings.Engine.Cameras.HasFlybys(level.Settings), FlagsOf(Version), infos, all.Length, arguments.Offset, remaining, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public FlybyResult AddFlyby(AddFlybyArguments arguments)
    {
        Level level = Level;

        if (!level.Settings.Engine.Cameras.HasFlybys(level.Settings))
            throw new CommandRefusedException($"{Version} plays no flyby sequences; they are from TR4 on, and in TRX when the level does not convert its flyby cameras to cinematic frames.", PopupType.Info);

        Room room = objects.ResolveRoom(arguments.Room);

        RoomSectors.EnsureInside(room, arguments.X, arguments.Z);

        if (!float.IsFinite(arguments.Height))
            throw new CommandInvalidArgumentsException("The height must be a finite number of world units.");

        CheckSequence(arguments.Sequence);

        int next = FlybySequences.NextNumber(level, arguments.Sequence);
        int number = arguments.Number ?? next;

        CheckByte(number, "number");

        FlybyCameraInstance[] sequence = [.. FlybySequences.Find(level, arguments.Sequence)?.Cameras ?? []];
        FlybyCameraInstance[] shifted = [.. sequence.Where(camera => camera.Number >= number)];

        if (shifted.Any(static camera => camera.Number >= CameraRules.MaxFlybyNumber))
            throw new CommandRefusedException($"Sequence {arguments.Sequence} has a camera with the number {CameraRules.MaxFlybyNumber}, which cannot move up; give a free number or renumber the sequence with flybys.edit.", PopupType.Warning);

        FlybyCameraInstance? previous = sequence.Where(camera => camera.Number < number).LastOrDefault();
        var camera = new FlybyCameraInstance
        {
            Sequence = (ushort)arguments.Sequence,
            Number = (ushort)number
        };

        // The editor copies the view of the camera before the new one (the FlybyCameraInstance constructor).
        if (previous is not null)
        {
            camera.Fov = previous.Fov;
            camera.RotationY = previous.RotationY;
            camera.RotationX = previous.RotationX;
            camera.Roll = previous.Roll;
            camera.DofDistance = previous.DofDistance;
            camera.DofRange = previous.DofRange;
            camera.DofStrength = previous.DofStrength;
            camera.DofMode = previous.DofMode;
        }

        if (arguments.Rotation is { } rotation)
            (camera.RotationY, camera.RotationX, camera.Roll) = CheckRotation(rotation);

        if (arguments.Speed is { } speed)
            camera.Speed = CheckSpeed(speed);

        if (arguments.Fov is { } fov)
            camera.Fov = CheckFov(fov);

        if (arguments.Timer is { } timer)
            camera.Timer = CheckTimer(timer);

        if (arguments.Flags is { } flags)
            camera.Flags = CheckFlags(flags);

        Editor current = Current;

        foreach (FlybyCameraInstance moved in shifted)
        {
            current.UndoManager.Push(new ObjectStateUndoInstance(current.UndoManager, moved, ObjectStateCaptures.Flyby(moved)));
            moved.Number++;
            current.ObjectChange(moved, ObjectChangeType.Change);
        }

        camera.Position = room.GetFloorMidpointPosition(arguments.X, arguments.Z) + new Vector3(0.0f, arguments.Height, 0.0f);
        room.AddObject(level, camera);
        NewObjectIds.Give(current.Level, [camera]);
        current.ObjectChange(camera, ObjectChangeType.Add);
        current.UndoManager.PushObjectCreated(camera);

        List<string> changed = ["sequence", "number", "timer", "speed", "fov", "rotation", "flags"];

        if (Level.Settings.Engine.Cameras.HasDepthOfField)
            changed.Add("depthOfField");

        return new FlybyResult(Entry(camera, new ObjectAddressBook(level)), changed, shifted.Length, NotesOf(camera));
    }

    /// <inheritdoc />
    public FlybyResult EditFlyby(EditFlybyArguments arguments)
    {
        FlybyCameraInstance camera = objects.Resolve(arguments.Camera) as FlybyCameraInstance
            ?? throw new CommandInvalidArgumentsException("The object is no flyby camera; flybys.list gives the addresses of the flyby cameras.");

        if (arguments.Flags is not null && (arguments.SetFlags is not null || arguments.ClearFlags is not null))
            throw new CommandInvalidArgumentsException("Give either all the flags or the flags to set and clear, not both.");

        if (arguments.DepthOfField is not null && !Level.Settings.Engine.Cameras.HasDepthOfField)
            throw new CommandRefusedException($"Only Tomb Engine has the depth of field of a flyby camera; the level is {Version}.", PopupType.Info);

        int sequence = arguments.Sequence is { } newSequence && newSequence != camera.Sequence ? CheckSequence(newSequence) : camera.Sequence;
        int number = arguments.Number is { } newNumber ? CheckByte(newNumber, "number") : camera.Number;
        short timer = arguments.Timer is { } newTimer ? CheckTimer(newTimer) : camera.Timer;
        float speed = arguments.Speed is { } newSpeed ? CheckSpeed(newSpeed) : camera.Speed;
        float fov = arguments.Fov is { } newFov ? CheckFov(newFov) : camera.Fov;
        (float Y, float X, float Roll) rotation = arguments.Rotation is { } newRotation ? CheckRotation(newRotation) : (camera.RotationY, camera.RotationX, camera.Roll);
        ushort flags = arguments.Flags is { } allFlags ? CheckFlags(allFlags) : camera.Flags;

        foreach (int bit in arguments.SetFlags ?? [])
            flags = (ushort)(flags | (1 << CheckBit(bit)));

        foreach (int bit in arguments.ClearFlags ?? [])
            flags = (ushort)(flags & ~(1 << CheckBit(bit)));

        if (arguments.SetFlags is { } set && arguments.ClearFlags is { } clear && set.Intersect(clear).Any())
            throw new CommandInvalidArgumentsException("A bit is both set and cleared.");

        FlybyDepthOfField? dof = arguments.DepthOfField is { } given ? CheckDepthOfField(given) : null;
        var changed = new List<string>();

        if (sequence != camera.Sequence)
            changed.Add("sequence");

        if (number != camera.Number)
            changed.Add("number");

        if (timer != camera.Timer)
            changed.Add("timer");

        if (speed != camera.Speed)
            changed.Add("speed");

        if (fov != camera.Fov)
            changed.Add("fov");

        if (rotation != (camera.RotationY, camera.RotationX, camera.Roll))
            changed.Add("rotation");

        if (flags != camera.Flags)
            changed.Add("flags");

        if (dof is not null && dof != DepthOfFieldOf(camera))
            changed.Add("depthOfField");

        if (changed.Count > 0)
        {
            Editor current = Current;

            current.UndoManager.Push(new ObjectStateUndoInstance(current.UndoManager, camera, ObjectStateCaptures.Flyby(camera)));

            camera.Sequence = (ushort)sequence;
            camera.Number = (ushort)number;
            camera.Timer = timer;
            camera.Speed = speed;
            camera.Fov = fov;
            (camera.RotationY, camera.RotationX, camera.Roll) = rotation;
            camera.Flags = flags;

            if (dof is not null)
            {
                camera.DofMode = dof.Mode;
                camera.DofDistance = dof.Distance;
                camera.DofRange = dof.Range;
                camera.DofStrength = dof.Strength;
            }

            current.ObjectChange(camera, ObjectChangeType.Change);
        }

        return new FlybyResult(Entry(camera, new ObjectAddressBook(Level)), changed, 0, NotesOf(camera));
    }

    private static int CheckByte(int value, string name)
        => value is >= 0 and <= CameraRules.MaxFlybyNumber
            ? value
            : throw new CommandInvalidArgumentsException($"The {name} {value} is out of range; give from 0 to {CameraRules.MaxFlybyNumber}.");

    private int CheckSequence(int sequence)
    {
        int max = Level.Settings.Engine.Cameras.MaxFlybySequence;

        return sequence >= 0 && sequence <= max
            ? sequence
            : throw new CommandInvalidArgumentsException($"The sequence {sequence} is out of range; {Version} levels have the flyby sequences 0 to {max}.");
    }

    private static int CheckBit(int bit)
        => bit is >= 0 and < CameraRules.FlybyFlagCount
            ? bit
            : throw new CommandInvalidArgumentsException($"The flag bit {bit} is out of range; give from 0 to {CameraRules.FlybyFlagCount - 1}.");

    private static ushort CheckFlags(int flags)
        => flags is >= 0 and <= ushort.MaxValue
            ? (ushort)flags
            : throw new CommandInvalidArgumentsException($"The flags {flags} are out of range; give from 0 to {ushort.MaxValue}.");

    private static short CheckTimer(int timer)
        => timer is >= short.MinValue and <= short.MaxValue
            ? (short)timer
            : throw new CommandInvalidArgumentsException($"The timer {timer} is out of range; give from {short.MinValue} to {short.MaxValue}.");

    private static float CheckSpeed(float speed)
        => float.IsFinite(speed) && speed >= 0.0f && speed <= FlybyCameraInstance.MaxFlybySpeed
            ? speed
            : throw new CommandInvalidArgumentsException($"The speed {speed} is out of range; give from 0 to {FlybyCameraInstance.MaxFlybySpeed:0.##}.");

    private static float CheckFov(float fov)
        => float.IsFinite(fov) && fov >= 0.0f && fov <= CameraRules.MaxFlybyFov
            ? fov
            : throw new CommandInvalidArgumentsException($"The field of view {fov} is out of range; give from 0 to {CameraRules.MaxFlybyFov} degrees.");

    private static (float Y, float X, float Roll) CheckRotation(FlybyRotation rotation)
    {
        if (!float.IsFinite(rotation.Y) || !float.IsFinite(rotation.X) || !float.IsFinite(rotation.Roll))
            throw new CommandInvalidArgumentsException("The rotation must be finite numbers of degrees.");

        if (rotation.X < -90.0f || rotation.X > 90.0f)
            throw new CommandInvalidArgumentsException($"The tilt {rotation.X} is out of range; give from -90 to 90 degrees.");

        // The setters wrap the turn and the roll to 0 to 360, so the comparison with the camera sees 360 as 0.
        var probe = new FlybyCameraInstance { RotationY = rotation.Y, RotationX = rotation.X, Roll = rotation.Roll };

        return (probe.RotationY, probe.RotationX, probe.Roll);
    }

    private static FlybyDepthOfField CheckDepthOfField(FlybyDepthOfField dof)
    {
        if (!float.IsFinite(dof.Distance) || dof.Distance < 0.0f || !float.IsFinite(dof.Range) || dof.Range < 0.0f)
            throw new CommandInvalidArgumentsException("The distance and the range of the depth of field must be finite numbers of world units from 0.");

        if (!float.IsFinite(dof.Strength) || dof.Strength < 0.0f || dof.Strength > 1.0f)
            throw new CommandInvalidArgumentsException($"The strength {dof.Strength} of the depth of field is out of range; give from 0 to 1.");

        if (!Enum.IsDefined(dof.Mode))
            throw new CommandInvalidArgumentsException($"The depth of field mode {dof.Mode} is not known.");

        return dof;
    }

    private static FlybyDepthOfField DepthOfFieldOf(FlybyCameraInstance camera)
        => new(camera.DofMode, camera.DofDistance, camera.DofRange, camera.DofStrength);

    private static IReadOnlyList<FlybyFlag> FlagsOf(TRVersion.Game version)
        => [.. Enumerable.Range(0, CameraRules.FlybyFlagCount).Select(bit => new FlybyFlag(bit, FlybyFlagNames.Of(bit, version)))];

    private FlybyCameraEntry Entry(FlybyCameraInstance camera, ObjectAddressBook book)
    {
        ObjectAddressBook.Entry entry = book.Find(camera) ?? throw new InvalidOperationException("The flyby camera is not part of the level.");
        int[] on = [.. Enumerable.Range(0, CameraRules.FlybyFlagCount).Where(bit => (camera.Flags & (1 << bit)) != 0)];

        FlybyValues values = new(
            camera.Sequence,
            camera.Number,
            camera.Timer,
            camera.Flags,
            on,
            camera.Speed,
            camera.Fov,
            new ObjectRotation(camera.RotationY, camera.RotationX, camera.Roll),
            Level.Settings.Engine.Cameras.HasDepthOfField ? DepthOfFieldOf(camera) : null);

        return new FlybyCameraEntry(entry.Summary, entry.Fingerprint, values);
    }

    private IReadOnlyList<string> NotesOf(FlybyCameraInstance camera)
    {
        var notes = new List<string>();

        if (!Level.Settings.Engine.Cameras.HasFlybys(Level.Settings))
            notes.Add($"{Version} plays no flyby sequences.");

        int sharing = FlybySequences.Find(Level, camera.Sequence)?.Cameras.Count(other => other.Number == camera.Number) ?? 0;

        if (sharing > 1)
            notes.Add($"{sharing} cameras of sequence {camera.Sequence} have the number {camera.Number}; the game plays only one of them.");

        if (FlybyLimits.DescribeSequence(Level.Settings, camera.Sequence) is { } wrongNumber)
            notes.Add(wrongNumber);

        return notes;
    }

    private ObjectAddressBook.Entry Find(ObjectInstance instance)
        => new ObjectAddressBook(Level).Find(instance) ?? throw new InvalidOperationException("The object is not part of the level.");
}
