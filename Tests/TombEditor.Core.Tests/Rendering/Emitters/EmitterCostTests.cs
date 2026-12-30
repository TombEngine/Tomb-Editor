using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Core.Tests.Rendering.Emitters;

/// <summary>What the emitters cost. The numbers are on the lines that start with COST; the test itself only holds what does not depend on the machine.</summary>
[TestClass]
[TestCategory("LevelRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class EmitterCostTests
{
    private const int RoomsPerRow = 10;
    private const int RoomSize = 8;
    private const int TorchesPerRoom = 5;
    private const int WarmUp = 5;

    // The variable makes the numbers steadier than a test run needs them.
    private static readonly int s_frames = int.TryParse(Environment.GetEnvironmentVariable("TOMBEDITOR_COST_FRAMES"), out int frames) ? frames : 8;

    private readonly record struct Cost(string State, double Commands, double Frame, long Bytes);

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void FiveHundredTorchesTakeNoMemoryOfAFrame(TRVersion.Game game)
        => MeasureLevel(game, "torches", static _ => EmitterKind.Flame);

    [TestMethod]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    public void FiveHundredSmokesTakeNoMemoryOfAFrame(TRVersion.Game game)
        => MeasureLevel(game, "smoke", static number => number % 2 == 0 ? EmitterKind.WhiteSmoke : EmitterKind.BlackSmoke);

    // The worst case: OCB 42 and a fall of almost sixteen sectors, which is as long as a drop lives.
    [TestMethod]
    [DataRow(0, 4)]
    [DataRow(1, 42)]
    [DataRow(16, 42)]
    [DataRow(64, 4)]
    [DataRow(64, 42)]
    public void WaterfallsTakeNoMemoryOfAFrame(int count, int ocb)
    {
        const float Middle = 15.0f * Level.SectorSizeUnit;
        var level = new EmitterLevel(TRVersion.Game.TombEngine);
        Room room = level.AddRoom(30, 30, ceiling: 17 * 1024);

        for (int number = 0; number < count; number++)
            level.Add(room, EmitterKind.Waterfall, new Vector3(Middle + (number % 4 * 256.0f), 16.0f * Level.SectorSizeUnit, 2048.0f + (number * 380.0f)), ocb);

        using var view = new EmitterView(level.Level, 1280, 720);
        view.Camera = new ArcBallCamera(new Vector3(Middle, 8.0f * Level.SectorSizeUnit, Middle), 0.2f, 0.4f, -1.57f, 1.57f, 22.0f * Level.SectorSizeUnit, 10, 1000000, 0.9f);

        // Frames after a change of the level, which look for the floor again.
        List<double> searches = [];

        for (int frame = -WarmUp; frame < s_frames; frame++)
        {
            view.Renderer.InvalidateWaterfalls();
            double time = view.Measure(true, null).Time.TotalMilliseconds;

            if (frame >= 0)
                searches.Add(time);
        }

        Console.WriteLine($"COST {count} waterfalls of OCB {ocb}, still, after a change: {GetTypical(searches):0.000} ms for the commands");
        Cost[] costs = [.. Measure(view, moves: false), .. Measure(view, moves: true)];

        foreach (Cost cost in costs)
            Console.WriteLine($"COST {count} waterfalls of OCB {ocb}, {cost.State}: {cost.Commands:0.000} ms for the commands, {cost.Frame:0.0} ms with the drawing, {cost.Bytes} bytes");

        Assert.IsTrue(costs[1].Bytes <= costs[0].Bytes && costs[3].Bytes <= costs[2].Bytes, $"{costs[1].Bytes} and {costs[3].Bytes} bytes instead of {costs[0].Bytes} and {costs[2].Bytes}.");
    }

    [TestMethod]
    public void ManySwarmsTakeNoMemoryOfAFrame()
        => MeasureLevel(TRVersion.Game.TombEngine, "fireflies", static _ => EmitterKind.Fireflies);

    private static void MeasureLevel(TRVersion.Game game, string name, Func<int, EmitterKind> getKind)
    {
        using var view = new EmitterView(CreateLevel(game, getKind), 1280, 720);
        float middle = RoomsPerRow * RoomSize * Level.SectorSizeUnit / 2.0f;

        (string Name, Camera Camera)[] cameras =
        [
            ("all rooms from above", new ArcBallCamera(new Vector3(middle, 0.0f, middle), 0.7f, 0.6f, -1.57f, 1.57f, 40.0f * Level.SectorSizeUnit, 10, 1000000, 0.9f)),
            ("inside a room", new ArcBallCamera(new Vector3(middle + 4096.0f, 1000.0f, middle + 4096.0f), 0.2f, 0.6f, -1.57f, 1.57f, 3.0f * Level.SectorSizeUnit, 10, 1000000, 0.9f))
        ];

        foreach ((string place, Camera camera) in cameras)
        {
            view.Camera = camera;

            // The textures of the rooms are prepared again when the time comes or goes, which is not to be measured.
            Cost[] costs = [.. Measure(view, moves: false), .. Measure(view, moves: true)];

            foreach (Cost cost in costs)
                Console.WriteLine($"COST {game}, {name}, {place}, {cost.State}: {cost.Commands:0.000} ms for the commands, {cost.Frame:0.0} ms with the drawing, {cost.Bytes} bytes");

            Assert.IsTrue(costs[1].Bytes <= costs[0].Bytes, $"{place}: {costs[1].Bytes} bytes instead of {costs[0].Bytes}.");
            Assert.IsTrue(costs[3].Bytes <= costs[2].Bytes, $"{place}: {costs[3].Bytes} bytes instead of {costs[2].Bytes}.");
        }
    }

    // The frames with and without the emitters take turns, so that a busy machine slows down both.
    private static Cost[] Measure(EmitterView view, bool moves)
    {
        List<(double Commands, double Frame, long Bytes)> without = [], with = [];

        for (int frame = -WarmUp; frame < s_frames; frame++)
        {
            foreach (bool shows in new[] { false, true })
            {
                long start = Stopwatch.GetTimestamp();
                (TimeSpan commands, long bytes) = view.Measure(shows, moves ? TimeSpan.FromMilliseconds(5000.0 + (frame * 34.0)) : null);

                // The first frames fill the lists that later ones use again.
                if (frame >= 0)
                    (shows ? with : without).Add((commands.TotalMilliseconds, Stopwatch.GetElapsedTime(start).TotalMilliseconds, bytes));
            }
        }

        return [Summarize(moves ? "off with moving textures" : "off", without), Summarize(moves ? "moving" : "still", with)];
    }

    private static Cost Summarize(string state, List<(double Commands, double Frame, long Bytes)> samples)
        => new(state, GetTypical(samples.Select(static sample => sample.Commands)), GetTypical(samples.Select(static sample => sample.Frame)), GetTypical(samples.Select(static sample => sample.Bytes)));

    // The lower quarter, because other programs only make a frame slower.
    private static TNumber GetTypical<TNumber>(IEnumerable<TNumber> values)
        => values.Order().ElementAt(s_frames / 4);

    private static Level CreateLevel(TRVersion.Game game, Func<int, EmitterKind> getKind)
    {
        var level = new EmitterLevel(game);

        for (int number = 0; number < RoomsPerRow * RoomsPerRow; number++)
        {
            Room room = level.AddRoom(RoomSize, RoomSize, new VectorInt3(number % RoomsPerRow * RoomSize, 0, number / RoomsPerRow * RoomSize));

            for (int torch = 0; torch < TorchesPerRoom; torch++)
                level.Add(room, getKind(torch), new Vector3(1500.0f + (torch * 1200.0f), 300.0f, 1500.0f + (torch * 2 % TorchesPerRoom * 1200.0f)));
        }

        return level.Level;
    }
}
