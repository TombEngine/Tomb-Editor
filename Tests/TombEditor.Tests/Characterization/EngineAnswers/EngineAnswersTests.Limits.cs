using Moq;
using TestSupport;
using TombEditor.Features.Dialogs.ResizeRoom;
using TombEditor.Features.StatisticsBar;
using TombEditor.Rooms;
using TombEditor.Sessions;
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
        AskAboutTheHeights(table, bench);
    }

    private static void AskAboutRoomSizes(EngineTable table, EngineBench bench)
    {
        table.Section("Room sizes");

        // The hall has 10 by 10 sectors with its walls.
        ResizeRoomWindowViewModel Window(TRVersion.Game engine, int size = 10)
            => bench.Open(engine).Workspace.MakeWindow<ResizeRoomWindowViewModel>(bench.Handles.Hall, new RectangleInt2(0, 0, size - 1, 9));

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

        foreach (int size in new[] { 31, 32, 33 })
        {
            table.Ask($"merge into a room of {size} sectors: the limit that the editor asks about", engine =>
            {
                MoveIsland(bench.Open(engine), size - 6);

                int? asked = null;

                _ = bench.Workspace.Get<RoomMerging>().Merge([bench.Handles.Annex, bench.Handles.Island], static _ => true, (_, limit) =>
                {
                    asked = limit;
                    return false;
                });

                return asked is { } limit ? limit : "nothing";
            });
        }
    }

    // Puts the island beside the annex, with its first sector so many sectors from the first one of the annex.
    private static void MoveIsland(EngineBench bench, int sectors)
        => bench.Handles.Island.Position = new VectorInt3(bench.Handles.Annex.Position.X + sectors, 0, 0);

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
        var bar = bench.Workspace.MakePanel<StatisticsBarViewModel>(Mock.Of<ICurrent<ILevelStatistics>>(current => current.Value == Mock.Of<ILevelStatistics>(service => service.Current == statistics)));
        string? warning = bar.LimitWarning;

        bar.Cleanup();

        return string.IsNullOrEmpty(warning) ? null : warning;
    }

    private static void AskAboutTheHeights(EngineTable table, EngineBench bench)
    {
        table.Section("Heights");

        foreach (bool everywhere in new[] { false, true })
        {
            string setting = everywhere ? "on" : "off";

            table.Ask($"statistics bar: the step height is shown, with step heights for every engine {setting}", engine =>
                bench.While(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines, everywhere,
                    () => Of(bench, static opened => opened.Workspace.MakePanel<StatisticsBarViewModel>(), static bar => bar.Cleanup(), static bar => bar.IsStepHeightVisible)(engine)));
        }
    }
}
