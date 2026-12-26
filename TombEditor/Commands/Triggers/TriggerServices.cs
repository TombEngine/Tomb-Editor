#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Triggers;
using TombLib.Utils;

namespace TombEditor.Commands.Triggers;

/// <summary>
/// The cores of the Triggers command group (see <see cref="ITriggerServices"/>). The service belongs to one level session.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="lookup">Finds the objects and the rooms that the arguments name.</param>
public sealed class TriggerServices(LevelSession session, EditorUndoManager history, ILevelDocument document, ObjectLookup lookup) : ITriggerServices
{
    private const int MaxListedWalls = 8;

    private Level Level
        => session.Level;

    private LevelSettings Settings
        => Level.Settings;

    /// <inheritdoc />
    public TriggerOptionsResult Options(TriggerOptionsArguments arguments)
    {
        TriggerType type = arguments.Type ?? TriggerType.Trigger;
        IReadOnlyList<TriggerType> types = TriggerSlots.TypesOf(Settings);

        EnsureType(type);

        IReadOnlyList<TriggerTargetType> targetTypes = TriggerSlots.TargetTypesOf(Settings, type);
        ITriggerParameter? plugin = arguments.Plugin is { } pluginNumber ? Plugin(new TriggerValue(Number: pluginNumber)) : null;
        var parameters = new List<TriggerParameterInfo>();
        IReadOnlyList<TriggerTargetTypeInfo> overview = [];
        TriggerChoicePage? page = null;

        if (arguments.TargetType is { } targetType)
        {
            EnsureTargetType(type, targetType);

            ITriggerParameter? target = arguments.Target is { } targetNumber ? Number(targetNumber, "target") : null;
            ITriggerParameter? timer = arguments.Timer is { } timerNumber ? Number(timerNumber, "timer") : null;
            TriggerSlots slots = TriggerSlots.For(Settings, type, targetType, target, timer, plugin);

            parameters.AddRange(SlotsOf(slots).Select(pair => Describe(pair.Name, pair.Slot)));

            if (arguments.Choices is { } name)
                page = Page(name, SlotOf(slots, name), arguments);
        }
        else if (arguments.Choices is not null)
        {
            throw new CommandInvalidArgumentsException("Give a target type with choices: the numbers of a parameter depend on it.");
        }
        else
        {
            overview = [.. targetTypes.Select(candidate => Overview(type, candidate, plugin))];
        }

        TriggerOptionsResult result = new(Settings.GameVersion, types, type, targetTypes, overview, arguments.TargetType, parameters, page, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public TriggerResult Add(AddTriggerArguments arguments)
    {
        Room room = lookup.ResolveRoom(arguments.Room);
        RectangleInt2 area = arguments.Area.ToArea(arguments.Room, room);
        byte codeBits = CheckCodeBits(arguments.CodeBits);
        Composed composed = Compose(arguments.Type, arguments.TargetType, arguments.Target, arguments.Timer, arguments.Extra, arguments.Plugin, null);

        CheckOneShot(arguments.OneShot, composed.TargetType);

        var trigger = new TriggerInstance(area)
        {
            TriggerType = composed.Type,
            TargetType = composed.TargetType,
            Target = composed.Target,
            Timer = composed.Timer,
            Extra = composed.Extra,
            Plugin = composed.Plugin,
            OneShot = arguments.OneShot,
            CodeBits = codeBits
        };

        var notes = new List<string>();

        AllocateScriptIds(composed, notes);

        room.AddObject(Level, trigger);
        document.AnnounceObjectChange(trigger, ObjectChangeType.Add);
        document.AnnounceRoomSectorPropertiesChange(room);
        history.PushSectorObjectCreated(trigger);

        NoteWalls(room, area, notes);
        NoteMisreadValues(room, trigger, notes);

        return Describe(trigger, ["area", "type", "targetType", "target", "timer", "extra", "plugin", "oneShot", "codeBits"], notes);
    }

    /// <inheritdoc />
    public TriggerResult Edit(EditTriggerArguments arguments)
    {
        TriggerInstance trigger = lookup.Resolve(arguments.Trigger) as TriggerInstance
            ?? throw new CommandInvalidArgumentsException("The object is no trigger; triggers.list gives the addresses of the triggers.");

        Room room = trigger.Room ?? throw new CommandRefusedException("The trigger is not part of a room.", PopupType.Warning);
        RectangleInt2 area = arguments.Area is { } rect ? rect.ToArea(RoomLookup.GetSlot(Level, room), room) : trigger.Area;
        byte codeBits = arguments.CodeBits is { } bits ? CheckCodeBits(bits) : trigger.CodeBits;
        Composed composed = Compose(arguments.Type ?? trigger.TriggerType, arguments.TargetType ?? trigger.TargetType, arguments.Target, arguments.Timer, arguments.Extra, arguments.Plugin, trigger);
        bool oneShot = arguments.OneShot ?? (trigger.OneShot && !IsEvent(composed.TargetType));

        CheckOneShot(oneShot, composed.TargetType);

        List<string> changed = Differences(trigger, area, composed, oneShot, codeBits);
        var notes = new List<string>();

        if (changed.Count == 0)
            return Describe(trigger, changed, notes);

        AllocateScriptIds(composed, notes);

        history.Push(new ObjectStateUndoInstance(history, trigger, ObjectStateCaptures.Trigger(trigger)));

        if (area != trigger.Area)
            ObjectStateCaptures.MoveTrigger(room, trigger, area);

        trigger.TriggerType = composed.Type;
        trigger.TargetType = composed.TargetType;
        trigger.Target = composed.Target;
        trigger.Timer = composed.Timer;
        trigger.Extra = composed.Extra;
        trigger.Plugin = composed.Plugin;
        trigger.OneShot = oneShot;
        trigger.CodeBits = codeBits;

        document.AnnounceObjectChange(trigger, ObjectChangeType.Change);
        document.AnnounceRoomSectorPropertiesChange(room);

        NoteWalls(room, trigger.Area, notes);
        NoteMisreadValues(room, trigger, notes);

        return Describe(trigger, changed, notes);
    }

    // The type, the target type and the parameters of a trigger, settled against what the parameters take: a parameter that is given must fit, one that is left out keeps its value while it
    // fits, and is cleared or set to 0 otherwise.
    private sealed record Composed(TriggerType Type, TriggerTargetType TargetType, ITriggerParameter? Target, ITriggerParameter? Timer, ITriggerParameter? Extra, ITriggerParameter? Plugin);

    private Composed Compose(
        TriggerType type,
        TriggerTargetType targetType,
        TriggerValue? targetValue,
        TriggerValue? timerValue,
        TriggerValue? extraValue,
        TriggerValue? pluginValue,
        TriggerInstance? existing)
    {
        EnsureType(type, existing);
        EnsureTargetType(type, targetType, existing);

        ITriggerParameter? plugin = pluginValue is { } given ? Plugin(given) : existing?.Plugin ?? new TriggerParameterUshort(0);
        bool keepsItsKind = existing?.TriggerType == type && existing.TargetType == targetType;
        ITriggerParameter? rawTarget = targetValue is { } target ? Raw(target, "target") : null;
        ITriggerParameter? rawTimer = timerValue is { } timer ? Raw(timer, "timer") : null;

        // The range of the target of a TRNG action depends on the timer, and the range of the timer of a flip effect on the target: the values that the trigger will have decide both.
        TriggerSlots first = TriggerSlots.For(Settings, type, targetType, rawTarget ?? existing?.Target, rawTimer ?? existing?.Timer, plugin, existing);
        ITriggerParameter? settledTarget = Settle(first.Target, targetValue, rawTarget, existing?.Target, keepsItsKind, "target", type, targetType);
        ITriggerParameter? settledTimer = Settle(first.Timer, timerValue, rawTimer, existing?.Timer, keepsItsKind, "timer", type, targetType);

        TriggerSlots slots = TriggerSlots.For(Settings, type, targetType, settledTarget, settledTimer, plugin, existing);
        ITriggerParameter? rawExtra = extraValue is { } extra ? Raw(extra, "extra") : null;
        ITriggerParameter? settledExtra = Settle(slots.Extra, extraValue, rawExtra, existing?.Extra, keepsItsKind, "extra", type, targetType);

        var draft = new TriggerInstance(RectangleInt2.Zero)
        {
            TriggerType = type,
            TargetType = targetType,
            Target = settledTarget,
            Timer = settledTimer,
            Extra = settledExtra,
            Plugin = plugin
        };

        if (!TriggerSlots.IsValid(Settings, draft))
            throw new CommandInvalidArgumentsException($"The parameters do not fit a {EnumNames.Of(type)} trigger with the target type {EnumNames.Of(targetType)}; triggers.options says what each parameter takes.");

        return new Composed(type, targetType, settledTarget, settledTimer, settledExtra, plugin);
    }

    private ITriggerParameter? Settle(TriggerSlot slot, TriggerValue? value, ITriggerParameter? raw, ITriggerParameter? existing, bool keepsItsKind, string name, TriggerType type, TriggerTargetType targetType)
    {
        if (value is not null)
        {
            if (slot.IsUnused)
                throw new CommandInvalidArgumentsException($"A {EnumNames.Of(type)} trigger with the target type {EnumNames.Of(targetType)} has no {name}; leave it out.");

            ITriggerParameter? settled = value.Number is { } number ? slot.ResolveNumber(number, Level) : raw;

            if (settled is null || !slot.Accepts(settled))
                throw new CommandInvalidArgumentsException($"The {name} of a {EnumNames.Of(type)} trigger with the target type {EnumNames.Of(targetType)} takes {Describe(slot)}.");

            CheckEventSet(slot, settled, name);

            return settled;
        }

        if (existing is not null && slot.Accepts(existing) && (existing is not TriggerParameterUshort kept || Keeps(slot, kept, keepsItsKind)))
            return existing;

        if (slot.IsUnused)
            return null;

        return slot.ResolveNumber(0, Level)
            ?? throw new CommandInvalidArgumentsException($"Give the {name}: a {EnumNames.Of(type)} trigger with the target type {EnumNames.Of(targetType)} takes {Describe(slot)}.");
    }

    // The trigger window also takes a number that the level file has no room for. A trigger with such a number keeps it until its kind changes.
    private bool Keeps(TriggerSlot slot, TriggerParameterUshort existing, bool keepsItsKind)
        => slot.TakesAnyNumber && keepsItsKind || slot.ResolveNumber(slot.NumberOf(existing), Level) is not null;

    // The value of a parameter as the agent gave it, before the range of the parameter is known: a number has no words yet.
    private ITriggerParameter Raw(TriggerValue value, string name)
    {
        int given = (value.Number is null ? 0 : 1) + (value.Text is null ? 0 : 1) + (value.Object is null ? 0 : 1) + (value.Room is null ? 0 : 1);

        if (given != 1)
            throw new CommandInvalidArgumentsException($"Give the {name} as exactly one of number, text, object or room.");

        if (value.Number is { } number)
            return Number(number, name);

        if (value.Text is { } text)
        {
            return string.IsNullOrEmpty(text)
                ? throw new CommandInvalidArgumentsException($"The text of the {name} is empty; give the name of an event set.")
                : new TriggerParameterString(text);
        }

        if (value.Object is { } target)
            return lookup.Resolve(target);

        return lookup.ResolveRoom(value.Room ?? 0);
    }

    private static TriggerParameterUshort Number(int number, string name)
    {
        if (number < short.MinValue || number > ushort.MaxValue)
            throw new CommandInvalidArgumentsException($"The {name} {number} is out of range; triggers.options says from which number to which number a parameter goes.");

        return new TriggerParameterUshort(unchecked((ushort)number));
    }

    private ITriggerParameter Plugin(TriggerValue value)
    {
        if (!Settings.Engine.Triggers.HasPlugins)
            throw new CommandInvalidArgumentsException("Only a trigger of TRNG or TRNG Community Edition has a plugin; leave it out.");

        if (value.Number is not { } number || value.Text is not null || value.Object is not null || value.Room is not null)
            throw new CommandInvalidArgumentsException("Give the plugin as a number: 0 for TRNG itself, or a plugin that triggers.options lists.");

        if (number == 0)
            return new TriggerParameterUshort(0);

        TriggerSlot slot = TriggerSlots.For(Settings, TriggerType.Trigger, TriggerTargetType.FlipEffect, null, null, null).Plugin;

        return slot.ResolveNumber(number, Level) ?? throw new CommandInvalidArgumentsException($"The level has no plugin {number}: Script.txt of the script folder names it (Plugin=), and its .trg file lies in the Plugins folder of the game. triggers.options with targetType flipEffect and choices plugin lists the plugins.");
    }

    private void CheckEventSet(TriggerSlot slot, ITriggerParameter value, string name)
    {
        if (slot.EventSets is not { } kind || value is not TriggerParameterString text)
            return;

        List<EventSet> sets = kind == TriggerEventSetKind.Volume ? Settings.VolumeEventSets : Settings.GlobalEventSets;

        if (!sets.Any(set => set.Name == text.Value))
            throw new CommandInvalidArgumentsException($"The level has no {kind.ToString().ToLowerInvariant()} event set named '{text.Value}' for the {name}; eventSets.list lists them.");
    }

    private void EnsureType(TriggerType type, TriggerInstance? existing = null)
    {
        IReadOnlyList<TriggerType> types = TriggerSlots.TypesOf(Settings, existing);

        if (!types.Contains(type))
            throw new CommandRefusedException($"{Settings.GameVersion} has no {EnumNames.Of(type)} triggers; it has {string.Join(", ", types.Select(EnumNames.Of))}.", PopupType.Info);
    }

    private void EnsureTargetType(TriggerType type, TriggerTargetType targetType, TriggerInstance? existing = null)
    {
        IReadOnlyList<TriggerTargetType> targetTypes = TriggerSlots.TargetTypesOf(Settings, type, existing);

        if (!targetTypes.Contains(targetType))
            throw new CommandRefusedException($"A {EnumNames.Of(type)} trigger in {Settings.GameVersion} has no target type {EnumNames.Of(targetType)}; it has {string.Join(", ", targetTypes.Select(EnumNames.Of))}.", PopupType.Info);
    }

    private static void CheckOneShot(bool oneShot, TriggerTargetType targetType)
    {
        if (oneShot && IsEvent(targetType))
            throw new CommandInvalidArgumentsException("A volumeEvent or globalEvent trigger cannot be one shot; the call counter of the event set limits how often it runs.");
    }

    private static bool IsEvent(TriggerTargetType targetType)
        => targetType is TriggerTargetType.VolumeEvent or TriggerTargetType.GlobalEvent;

    private static byte CheckCodeBits(int codeBits)
        => codeBits is >= 0 and <= 31 ? (byte)codeBits : throw new CommandInvalidArgumentsException($"The code bits {codeBits} are out of range; give a number from 0 to 31.");

    // The NG engines name the objects of their triggers by script id, as the trigger window does when the user confirms a trigger.
    private void AllocateScriptIds(Composed composed, List<string> notes)
    {
        if (!Settings.Engine.Objects.HasScriptIds)
            return;

        foreach (ITriggerParameter? parameter in new[] { composed.Target, composed.Timer, composed.Extra })
        {
            if (parameter is IHasScriptID { ScriptId: null } scripted)
            {
                scripted.AllocateNewScriptId();
                notes.Add($"The object {parameter} got the script id {scripted.ScriptId}, which TRNG triggers name it by; the undo of the trigger keeps the id.");
            }
        }
    }

    private void NoteMisreadValues(Room room, TriggerInstance trigger, List<string> notes)
    {
        notes.AddRange(SectorTimer.MisreadIn(Settings, room).Where(timer => timer.Setup == trigger).Select(timer => timer.Describe(Settings)));

        // The timer of a camera is one of its own.
        if (trigger is { TargetType: TriggerTargetType.Camera, Timer: TriggerParameterUshort { Key: > (ushort)short.MaxValue } negative })
            notes.Add($"The timer of the camera is negative, but {Settings.Engine.Name} reads it as {negative.Key & TriggerSlots.TimerLimit}: the timer of a camera has no sign.");

        notes.AddRange(TriggerMisreads.Of(Settings, trigger).Select(static misread => misread.Problem + " " + misread.Advice));
        NoteAwaitedObject(room, trigger, notes);
    }

    // The sectors of the trigger can hold different triggers, but one note is enough.
    private void NoteAwaitedObject(Room room, TriggerInstance trigger, List<string> notes)
    {
        for (int x = trigger.Area.X0; x <= trigger.Area.X1; x++)
        {
            for (int z = trigger.Area.Y0; z <= trigger.Area.Y1; z++)
            {
                if (AwaitedObjects.ProblemOf(Settings, SectorTriggerChain.Of(Settings, room.Sectors[x, z])) is { } problem)
                {
                    notes.Add(problem.Problem + " " + problem.Advice);
                    return;
                }
            }
        }
    }

    private static void NoteWalls(Room room, RectangleInt2 area, List<string> notes)
    {
        var walls = new List<string>();

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (room.Sectors[x, z].IsAnyWall)
                    walls.Add($"({x}, {z})");
            }
        }

        if (walls.Count > 0)
            notes.Add($"{walls.Count} sectors of the area are walls, where Lara cannot set the trigger off: {string.Join(", ", walls.Take(MaxListedWalls))}{(walls.Count > MaxListedWalls ? ", ..." : string.Empty)}.");
    }

    private static List<string> Differences(TriggerInstance trigger, RectangleInt2 area, Composed composed, bool oneShot, byte codeBits)
    {
        var changed = new List<string>();

        if (trigger.Area != area)
            changed.Add("area");

        if (trigger.TriggerType != composed.Type)
            changed.Add("type");

        if (trigger.TargetType != composed.TargetType)
            changed.Add("targetType");

        if (!Same(trigger.Target, composed.Target))
            changed.Add("target");

        if (!Same(trigger.Timer, composed.Timer))
            changed.Add("timer");

        if (!Same(trigger.Extra, composed.Extra))
            changed.Add("extra");

        if (!Same(trigger.Plugin, composed.Plugin))
            changed.Add("plugin");

        if (trigger.OneShot != oneShot)
            changed.Add("oneShot");

        if (trigger.CodeBits != codeBits)
            changed.Add("codeBits");

        return changed;
    }

    private static bool Same(ITriggerParameter? first, ITriggerParameter? second)
        => first is null ? second is null : first.Equals(second);

    private TriggerResult Describe(TriggerInstance trigger, IReadOnlyList<string> changed, IReadOnlyList<string> notes)
    {
        var book = new ObjectAddressBook(Level);
        ObjectAddressBook.Entry entry = book.Find(trigger) ?? throw new CommandRefusedException("The trigger is not part of a room.", PopupType.Warning);

        return new TriggerResult(ObjectDetailsReader.TriggerEntryOf(entry, Level, book), changed, notes);
    }

    private TriggerChoicePage Page(TriggerParameterName name, TriggerSlot slot, TriggerOptionsArguments arguments)
    {
        IReadOnlyList<TriggerChoice> all = slot.Choices(Level)
            ?? throw new CommandRefusedException($"The list of the {name.ToString().ToLowerInvariant()} could not be read: it needs the language file english.txt of the script folder.", PopupType.Info);

        TriggerChoiceEntry[] matches = [.. all
            .Where(choice => string.IsNullOrEmpty(arguments.Filter) || choice.Name.Contains(arguments.Filter, StringComparison.OrdinalIgnoreCase))
            .Select(static choice => new TriggerChoiceEntry(choice.Number, choice.Name))];

        (IReadOnlyList<TriggerChoiceEntry> page, int remaining) = AnswerPage.Take(matches, arguments.Offset, arguments.Limit);

        return new TriggerChoicePage(name, page, matches.Length, arguments.Offset, remaining);
    }

    private TriggerParameterInfo Describe(TriggerParameterName name, TriggerSlot slot)
    {
        return new TriggerParameterInfo(
            name,
            slot.IsUnused,
            slot.TakesNumbers,
            slot.TakesAnyNumber,
            slot.TakesAnyNumber ? slot.NumberMinimum : null,
            slot.TakesAnyNumber ? slot.NumberLimit : null,
            slot.TakesNumbers ? slot.Choices(Level)?.Count : 0,
            slot.ObjectKinds,
            slot.TakesRooms,
            slot.EventSets);
    }

    private static IEnumerable<(TriggerParameterName Name, TriggerSlot Slot)> SlotsOf(TriggerSlots slots)
    {
        yield return (TriggerParameterName.Target, slots.Target);
        yield return (TriggerParameterName.Timer, slots.Timer);
        yield return (TriggerParameterName.Extra, slots.Extra);
        yield return (TriggerParameterName.Plugin, slots.Plugin);
    }

    private static TriggerSlot SlotOf(TriggerSlots slots, TriggerParameterName name)
        => name switch
        {
            TriggerParameterName.Target => slots.Target,
            TriggerParameterName.Timer => slots.Timer,
            TriggerParameterName.Extra => slots.Extra,
            _ => slots.Plugin
        };

    // A target type in the short words of the overview. A list that depends on a number, which the overview does not have, is named with that number instead of as empty.
    private TriggerTargetTypeInfo Overview(TriggerType type, TriggerTargetType targetType, ITriggerParameter? plugin)
    {
        TriggerSlots slots = TriggerSlots.For(Settings, type, targetType, null, null, plugin);
        bool isCondition = type == TriggerType.ConditionNg;
        bool isFlipEffect = !isCondition && targetType == TriggerTargetType.FlipEffect && Settings.Engine.Triggers.FlipEffects != FlipEffectSet.AnyNumber;
        bool isNumberedByTimer = isCondition || targetType == TriggerTargetType.ActionNg;
        bool hasLists = Settings.Engine.Triggers.HasPlugins && (isFlipEffect || isNumberedByTimer);

        const string byTarget = "depends on the target: ask with targetType and target";
        const string byTimer = "depends on the timer: ask with targetType and timer";

        return new TriggerTargetTypeInfo(
            targetType,
            isNumberedByTimer ? byTimer : Describe(slots.Target),
            isFlipEffect ? byTarget : Describe(slots.Timer),
            hasLists ? (isFlipEffect ? byTarget : byTimer) : null,
            hasLists ? Describe(slots.Plugin) : null);
    }

    // The words of a slot, for the overview and for a refusal: what values it takes.
    private string Describe(TriggerSlot slot)
    {
        var parts = new List<string>();

        if (slot.TakesAnyNumber)
            parts.Add($"a number from {slot.NumberMinimum} to {slot.NumberLimit}");
        else if (slot.TakesNumbers)
            parts.Add($"one of {slot.Choices(Level)?.Count.ToString() ?? "the"} numbers that triggers.options lists with choices");

        if (slot.ObjectKinds.Count > 0)
            parts.Add("an object (" + string.Join(" or ", slot.ObjectKinds.Select(EnumNames.Of)) + ")");

        if (slot.TakesRooms)
            parts.Add("a room");

        if (slot.EventSets is { } kind)
            parts.Add($"the name of a {kind.ToString().ToLowerInvariant()} event set");

        return parts.Count == 0 ? "nothing" : string.Join(" or ", parts);
    }
}
