using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Utils;

namespace TestSupport;

/// <summary>
/// Runs the level compiler of a level's engine up to its enemy pathfinding data and writes that data as text: the boxes, the overlaps, the zones, the box
/// of every sector, and the warnings that the pathfinding step reported. The compiler has no entry point for this and a full build needs wads and a game
/// folder, so this calls its private steps by reflection (prepare the textures, build the rooms, find the reachable rooms, build the pathfinding data),
/// in the order of a full build; a rename fails with a message that says so.
/// </summary>
public static class CompiledPathfinding
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>Compiles the pathfinding data of a level with the compiler of its game version and returns it as text.</summary>
    /// <param name="level">The level, built for the game version to compile.</param>
    public static string Dump(Level level)
    {
        var reporter = new RecordingReporter();
        var text = new StringBuilder();

        if (level.IsTombEngine)
            DumpTombEngine(level, reporter, text);
        else
            DumpClassic(level, reporter, text);

        return text.ToString();
    }

    private static void DumpClassic(Level level, RecordingReporter reporter, StringBuilder text)
    {
        using var compiler = new LevelCompilerClassicTR(level, Path.Combine(Path.GetTempPath(), "pathfinding.tr4"), reporter);
        var sortedRooms = level.GetRearrangedRooms(reporter);

        Set(compiler, "_textureInfoManager", new TombLib.LevelData.Compilers.Util.TexInfoManager(level, reporter, 256));
        Set(compiler, "_sortedRooms", sortedRooms);
        Call(compiler, "BuildRooms");
        Call(compiler, "GetAllReachableRooms");

        reporter.Warnings.Clear();
        Call(compiler, "BuildPathFindingData");

        bool packed = level.Settings.GameVersion.Native() >= TRVersion.Game.TR3;
        var tempRooms = (IDictionary)Get(compiler, "_tempRooms");

        WriteRooms(text, sortedRooms);
        WriteWarnings(text, reporter);
        WriteList(text, "boxes", (IList)Get(compiler, "_boxes"), Fields);
        WriteList(text, "overlaps", (IList)Get(compiler, "_overlaps"), value => "0x" + ((ushort)value).ToString("X4"));
        WriteList(text, "zones", (IList)Get(compiler, "_zones"), Fields);
        WriteSectors(text, level, room =>
        {
            object tempRoom = tempRooms[room] ?? throw new InvalidOperationException("The compiler has no data of the room " + room.Name + ".");
            var sectors = (IList)Get(tempRoom, "Sectors", BindingFlags.Instance | BindingFlags.Public);
            return index => ClassicBox((ushort)BoxIndex(room, sectors, index), packed);
        });
    }

    private static void DumpTombEngine(Level level, RecordingReporter reporter, StringBuilder text)
    {
        using var compiler = new LevelCompilerTombEngine(level, Path.Combine(Path.GetTempPath(), "pathfinding.ten"), reporter);

        Set(compiler, "_textureInfoManager", new TombEngineTexInfoManager(level, reporter, 256));
        Call(compiler, "BuildRooms", CancellationToken.None);
        Call(compiler, "GetAllReachableRooms");

        reporter.Warnings.Clear();
        Call(compiler, "BuildPathFindingData");

        var tempRooms = (IDictionary)Get(compiler, "_tempRooms");

        WriteRooms(text, level.Rooms);
        WriteWarnings(text, reporter);
        WriteList(text, "boxes", (IList)Get(compiler, "_boxes"), Fields);
        WriteList(text, "overlaps", (IList)Get(compiler, "_overlaps"), Fields);
        WriteList(text, "zones", (IList)Get(compiler, "_zones"), zone =>
        {
            var groups = (int[][])Get(zone, "Zones", BindingFlags.Instance | BindingFlags.Public);
            return string.Join(" | ", groups.Select(group => string.Join(" ", group.Select(value => Invariant.I(value)))));
        });
        WriteSectors(text, level, room =>
        {
            object tempRoom = tempRooms[room] ?? throw new InvalidOperationException("The compiler has no data of the room " + room.Name + ".");
            var sectors = (IList)Get(tempRoom, "Sectors", BindingFlags.Instance | BindingFlags.Public);
            return index =>
            {
                int box = (int)BoxIndex(room, sectors, index);
                return (box < 0 ? "." : Invariant.I(box), 0);
            };
        });
    }

    // The box index field of a compiled sector of a room.
    private static object BoxIndex(Room room, IList sectors, int index)
    {
        object sector = sectors[index] ?? throw new InvalidOperationException("The room " + room.Name + " has an empty sector.");
        return Get(sector, "BoxIndex", BindingFlags.Instance | BindingFlags.Public);
    }

    // The classic compilers keep the box of a sector above four bits of footstep sound from TR3 on, and give 0x7FF (TR3 on) or 0xFFFF for no box.
    private static (string Box, int Sound) ClassicBox(ushort value, bool packed)
    {
        int box = packed ? (value >> 4) & 0x7FF : value;
        int sound = packed ? value & 0xF : 0;

        return (box == (packed ? 0x7FF : 0xFFFF) ? "." : Invariant.I(box), sound);
    }

    // The rooms in the order the pathfinding step goes through them, with their slots in that order; the empty slots are left out.
    private static void WriteRooms(StringBuilder text, IReadOnlyList<Room?> rooms)
    {
        var entries = rooms.Select((room, slot) => room is null ? null : Invariant.I(slot) + " " + room.Name).OfType<string>();
        text.AppendLine("rooms in compiler order: " + string.Join(", ", entries));
    }

    private static void WriteWarnings(StringBuilder text, RecordingReporter reporter)
    {
        text.AppendLine("warnings: " + Invariant.I(reporter.Warnings.Count));

        foreach (string warning in reporter.Warnings)
            text.AppendLine("  " + warning);
    }

    private static void WriteList(StringBuilder text, string title, IList items, Func<object, string> format)
    {
        text.AppendLine(title + ": " + Invariant.I(items.Count));

        for (int i = 0; i < items.Count; i++)
            text.AppendLine("  " + Invariant.I(i) + ": " + format(items[i] ?? throw new InvalidOperationException("The list " + title + " has an empty entry.")));
    }

    // The box of every sector of every room, one line per row from the highest Z down, so the text reads like the top view of the editor. The footstep
    // sounds that share the word of the box index in the classic formats are listed once per room.
    private static void WriteSectors(StringBuilder text, Level level, Func<Room, Func<int, (string Box, int Sound)>> boxOfRoom)
    {
        text.AppendLine("sector boxes:");

        foreach (Room room in level.ExistingRooms)
        {
            Func<int, (string Box, int Sound)> sector = boxOfRoom(room);
            var sectors = Enumerable.Range(0, room.NumXSectors * room.NumZSectors).Select(sector).ToList();
            var sounds = sectors.Select(entry => entry.Sound).Distinct().Order();

            text.AppendLine("  " + room.Name + " (footstep sounds " + string.Join(" ", sounds.Select(sound => Invariant.I(sound))) + "):");

            for (int z = room.NumZSectors - 1; z >= 0; z--)
            {
                var row = Enumerable.Range(0, room.NumXSectors).Select(x => sectors[room.NumZSectors * x + z].Box.PadLeft(4));
                text.AppendLine("   " + string.Concat(row));
            }
        }
    }

    // The public fields of a compiled structure in the order of their declaration, as name=value.
    private static string Fields(object value)
    {
        var fields = value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public).OrderBy(field => field.MetadataToken);
        return string.Join(" ", fields.Select(field => field.Name + "=" + Convert.ToString(field.GetValue(value), System.Globalization.CultureInfo.InvariantCulture)));
    }

    private static object Get(object owner, string name, BindingFlags flags = Private)
    {
        FieldInfo field = owner.GetType().GetField(name, flags)
            ?? throw new InvalidOperationException($"The field {name} of {owner.GetType().Name} was not found; the test has to follow the change.");

        return field.GetValue(owner) ?? throw new InvalidOperationException($"The field {name} of {owner.GetType().Name} is empty.");
    }

    private static void Set(object owner, string name, object value)
    {
        FieldInfo field = owner.GetType().GetField(name, Private)
            ?? throw new InvalidOperationException($"The field {name} of {owner.GetType().Name} was not found; the test has to follow the change.");

        field.SetValue(owner, value);
    }

    private static void Call(object owner, string name, params object[] arguments)
    {
        MethodInfo method = owner.GetType().GetMethod(name, Private)
            ?? throw new InvalidOperationException($"The method {name} of {owner.GetType().Name} was not found; the test has to follow the change.");

        try
        {
            method.Invoke(owner, arguments);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
        }
    }

    private sealed class RecordingReporter : IProgressReporter
    {
        public List<string> Warnings { get; } = [];

        public void ReportWarn(string message)
            => Warnings.Add(message);

        public void ReportInfo(string message) { }

        public void ReportProgress(float progress, string message) { }

        public void RaiseDialog(IDialogDescription description) { }
    }
}
