using System.Reflection;
using System.Text;
using Moq;
using TestSupport;
using TombEditor.Features.Dialogs.ResizeRoom;
using TombEditor.Features.StatisticsBar;
using TombEditor.Settings;
using TombEditor.Statistics;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Statistics;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private const int MostCounted = 1 << 20;

    private static void AskAboutLimits(EngineTable table, EngineBench bench)
    {
        AskAboutRoomSizes(table, bench);
        AskWhatTheStatisticsBarMarks(table, bench);
        AskAboutTheRules(table, bench);
    }

    private static void AskAboutRoomSizes(EngineTable table, EngineBench bench)
    {
        table.Section("Room sizes");

        // The hall has 10 by 10 sectors with its walls.
        ResizeRoomWindowViewModel Window(TRVersion.Game engine, int size = 10)
            => bench.Open(engine).Editor.MakeWindow<ResizeRoomWindowViewModel>(bench.Handles.Hall, new RectangleInt2(0, 0, size - 1, 9));

        table.Ask("resize window: the recommended size", engine => Window(engine).RecommendedDimensions);
        table.Ask("resize window: the most sectors that a side grows by", engine => Window(engine).MaxXPositive);
        table.Ask("resize window: the most sectors that a side grows by, with larger rooms allowed", engine =>
        {
            ResizeRoomWindowViewModel window = Window(engine);

            window.AllowOversizedRooms = true;

            return window.MaxXPositive;
        });
        table.Ask("resize window: the text of the check box for larger rooms", engine => Window(engine).AllowOversizedText);

        foreach (int size in new[] { 31, 32, 33 })
        {
            table.Ask($"resize window: warns about a room of {size} sectors, with larger rooms allowed", engine =>
            {
                ResizeRoomWindowViewModel window = Window(engine, size);

                window.AllowOversizedRooms = true;

                return window.IsOversized;
            });
        }

        foreach (int size in new[] { 31, 32, 33, 255, 256 })
        {
            table.Ask($"rooms.resize to {size} sectors", engine => bench.Open(engine).Command("rooms.resize", new { room = 0, east = size - 10 }));
            table.Ask($"rooms.resize to {size} sectors, with larger rooms allowed", engine => bench.Open(engine).Command("rooms.resize", new { room = 0, east = size - 10, allowOversized = true }));
        }

        // An adjoining room is as long as its depth and the two walls.
        foreach (int depth in new[] { 28, 29, 30, 253, 254 })
            table.Ask($"rooms.create-adjoining of a depth of {depth}", engine => bench.Open(engine).Command("rooms.create-adjoining", new { room = FixtureLevel.IslandSlot, side = "left", depth }));

        foreach (int size in new[] { 31, 32, 33 })
        {
            table.Ask($"rooms.merge into a room of {size} sectors", engine =>
            {
                MoveIsland(bench.Open(engine), size - 6);

                return bench.Command("rooms.merge", new { rooms = new[] { FixtureLevel.AnnexSlot, FixtureLevel.IslandSlot } });
            });
            table.Ask($"rooms.build of a room of {size} sectors", engine => bench.Open(engine).Command("rooms.build", new { blueprint = Blueprint(size), x = 60, y = 0, z = 60 }));
        }

        // A corridor is as long as the gap and the two walls.
        foreach (int gap in new[] { 26, 27, 28, 200 })
        {
            table.Ask($"build.corridor over a gap of {gap} sectors", engine =>
            {
                MoveIsland(bench.Open(engine), 8 + gap);

                return bench.Command("build.corridor", new { from = FixtureLevel.AnnexSlot, to = FixtureLevel.IslandSlot, width = 1, height = 1024 });
            });
        }
    }

    // Puts the island beside the annex, with its first sector so many sectors from the first one of the annex.
    private static void MoveIsland(EngineBench bench, int sectors)
        => bench.Handles.Island.Position = new VectorInt3(bench.Handles.Annex.Position.X + sectors, 0, 0);

    private static string Blueprint(int size)
    {
        var text = new StringBuilder("plan\nz\\x");

        for (int x = 0; x < size; x++)
            text.Append(' ').Append(x);

        for (int z = 0; z < 4; z++)
        {
            text.Append('\n').Append(3 - z);

            for (int x = 0; x < size; x++)
                text.Append(z is 0 or 3 || x == 0 || x == size - 1 ? " #" : " .");
        }

        return text.ToString();
    }

    private static void AskWhatTheStatisticsBarMarks(EngineTable table, EngineBench bench)
    {
        table.Section("Limits that the statistics bar marks");

        (string Name, Func<int, LevelStatistics> With)[] counts =
        [
            ("objects of the level", static count => LevelStatistics.Empty with { LevelObjects = ObjectCounts.None with { Moveables = count } }),
            ("dynamic lights of a room", static count => LevelStatistics.Empty with { RoomObjects = ObjectCounts.None with { DynamicLights = count } }),
            ("vertices of a room", static count => LevelStatistics.Empty with { RoomVertices = count }),
            ("faces of a room", static count => LevelStatistics.Empty with { RoomFaces = count }),
            ("boxes", static count => LevelStatistics.Empty with { Compiled = new CompiledLevelCounts(count, 0, 0) }),
            ("overlaps", static count => LevelStatistics.Empty with { Compiled = new CompiledLevelCounts(0, count, 0) }),
            ("texture infos", static count => LevelStatistics.Empty with { Compiled = new CompiledLevelCounts(0, 0, count) })
        ];

        foreach ((string name, Func<int, LevelStatistics> with) in counts)
            table.Ask($"the lowest number of {name} that is marked", engine => LowestMarked(count => Warning(bench, with(count)), bench.Open(engine)));

        table.Ask("the lowest number of rooms that is marked", engine =>
        {
            Level level = bench.Open(engine).Level;
            Room[] rooms = [.. Enumerable.Range(0, level.Rooms.Length).Select(index => level.Rooms[index] ?? new Room(level, 3, 3, System.Numerics.Vector3.One, "Room " + index))];

            return LowestMarked(count =>
            {
                for (int index = 0; index < rooms.Length; index++)
                    level.Rooms[index] = index < count ? rooms[index] : null;

                return Warning(bench, LevelStatistics.Empty);
            }, bench, rooms.Length);
        });

        table.Ask("the lowest number of rooms with portals in the floor or the ceiling that is marked", engine =>
        {
            Level level = bench.Open(engine).Level;
            Room[] rooms = [.. Enumerable.Range(0, level.Rooms.Length).Select(index => new Room(level, 3, 3, System.Numerics.Vector3.One, "Room " + index))];

            // A portal has one in the other room, so the rooms go in pairs.
            for (int index = 0; index < rooms.Length; index += 2)
                rooms[index].AddObject(level, new PortalInstance(new RectangleInt2(1, 1, 1, 1), PortalDirection.Floor, rooms[index + 1]));

            return LowestMarked(count =>
            {
                for (int index = 0; index < rooms.Length; index++)
                    level.Rooms[index] = index < count ? rooms[index] : null;

                return Warning(bench, LevelStatistics.Empty);
            }, bench, rooms.Length);
        });
    }

    // The count is searched by halves: a count that is marked stays marked when it grows.
    private static EngineAnswer LowestMarked(Func<int, string?> warning, EngineBench bench, int most = MostCounted)
    {
        int free = 0;
        int marked = most;

        if (warning(most) is null)
            return new EngineAnswer("none");

        while (marked - free > 1)
        {
            int middle = free + ((marked - free) / 2);

            if (warning(middle) is null)
                free = middle;
            else
                marked = middle;
        }

        return new EngineAnswer(marked.ToString(System.Globalization.CultureInfo.InvariantCulture), warning(marked));
    }

    private static string? Warning(EngineBench bench, LevelStatistics statistics)
    {
        // The statistics of the editor are counted on another thread, so the bar gets them from a stand-in.
        FieldInfo field = typeof(Editor).GetField("_statistics", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(nameof(Editor), "_statistics");
        object? counted = field.GetValue(bench.Editor);

        field.SetValue(bench.Editor, Mock.Of<ILevelStatistics>(service => service.Current == statistics));

        try
        {
            var bar = new StatisticsBarViewModel(bench.Editor);
            string? warning = bar.LimitWarning;

            bar.Cleanup();

            return string.IsNullOrEmpty(warning) ? null : warning;
        }
        finally
        {
            field.SetValue(bench.Editor, counted);
        }
    }

    private static void AskAboutTheRules(EngineTable table, EngineBench bench)
    {
        table.Section("Heights, movement and enemies");

        foreach (bool everywhere in new[] { false, true })
        {
            string setting = everywhere ? "on" : "off";

            table.Ask($"statistics bar: the step height is shown, with step heights for every engine {setting}", engine =>
                bench.While(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines, everywhere,
                    () => Of(bench, static opened => new StatisticsBarViewModel(opened.Editor), static bar => bar.Cleanup(), static bar => bar.IsStepHeightVisible)(engine)));
            table.Ask($"geometry.raise by half a click, with step heights for every engine {setting}", engine =>
                bench.Open(engine).While(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines, everywhere,
                    () => bench.Command("geometry.raise", new { room = 0, area = OneSector, amount = 128, part = "qa" })));
        }

        void Rule(string question, Func<System.Text.Json.JsonElement, object?> read)
            => table.Ask("rules.get: " + question, engine => bench.Open(engine).Result("rules.get", null, read));

        Rule("the unit of the heights", static rules => rules.GetProperty("heightGrain").GetInt32());

        foreach (string move in new[] { "crawl", "climbableWalls", "monkeySwing" })
            Rule($"the engine has the move {move}", rules => rules.GetProperty("moves").GetProperty(move).GetBoolean());

        foreach (string limit in new[] { "roomSize", "roomCount", "verticalRoomCount", "moveableCount", "moveableSafeCount", "roomLightCount", "roomVertexCount", "roomFaceCount", "floorHeight", "boxCount", "overlapCount", "texturePages", "textureInfos" })
            Rule($"the limit {limit}", rules => rules.GetProperty("limits").GetProperty(limit).ToString() is { Length: > 0 } number ? number : "none");

        table.Ask("rules.set-movement of the crawl height", engine => bench.Open(engine).Command("rules.set-movement", new { crawlHeight = 512 }));
        table.Ask("build.stairs with steps of an eighth of a click", engine => bench.Open(engine).Command("build.stairs", new { room = FixtureLevel.IslandSlot, area = new { x0 = 1, z0 = 1, x1 = 1, z1 = 4 }, up = "north", rise = 32 }));

        table.Ask("pathfinding.summary: the kinds of enemy", engine => bench.Open(engine).Result("pathfinding.summary", new { },
            static result => result.GetProperty("kinds").EnumerateArray().Select(static kind => kind.GetProperty("kind").GetString())));

        foreach (string kind in new[] { "skeleton", "basic", "crocodile", "water", "amphibious", "human", "flyer" })
        {
            table.Ask($"pathfinding.reach of the kind {kind}", engine => bench.Open(engine).Command("pathfinding.reach",
                new { kind, from = new { room = 0, x = 6, z = 2 }, to = new { room = 0, x = 7, z = 2 } }));
        }

        table.Ask("level.playability: how the player finishes a level without a finish", engine => bench.Open(engine).Result("level.playability", new { },
            static result => new EngineAnswer("hint", result.GetProperty("finishHint").GetString())));
    }
}
