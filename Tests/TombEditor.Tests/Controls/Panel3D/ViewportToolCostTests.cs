using System.Diagnostics;
using System.Numerics;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// What a move of the pointer takes with the tools of extensions over a room full of added faces. The number of the faces may not show in the bytes, and without a tool nobody looks for them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportToolCostTests
{
    private const int Moves = 60;
    private const int Rounds = 6;

    // What is done, with which tool, and the most bytes that a move may take.
    private static readonly (string Name, string? Tool, bool IsStroke, long Bytes)[] s_uses =
    [
        ("hover without a tool", null, false, 150),
        ("hover of a tool", "Plain", false, 150),
        ("hover of a brush", "Brush", false, 300),
        ("stroke of a tool", "Plain", true, 2200),
        ("stroke of a tool for all sets", "Everything", true, 2200),
        ("stroke that keeps the press", "Pull", true, 500)
    ];

    [TestMethod]
    [Timeout(3 * Patience)]
    [DataRow(0)]
    [DataRow(4)]
    [DataRow(28)]
    public void AMove_TakesFewBytesOverAnyNumberOfAddedFaces(int parts)
    {
        LevelTool[] tools =
        [
            Tool("Plain", ReadAsync), Tool("Everything", ReadAsync) with { Targets = ToolTargets.Sectors | ToolTargets.AddedFaces },
            Tool("Brush", ReadAsync) with { Shape = new FloorBrush(500.0f) }, Tool("Pull", ReadAsync) with { KeepsPress = true }
        ];

        WithTools(tools, view =>
        {
            // Half of the sets cover the floor, and the others lie loose over it.
            for (int x = 1; parts > 0 && x < view.Room.NumXSectors - 1; x++)
            {
                for (int z = 1; z < view.Room.NumZSectors - 1; z++)
                    view.Room.Sectors[x, z].Looks.AddFaces(CreateGrid(parts, coversFace: (x + z) % 2 == 0));
            }

            view.Room.BuildGeometry();
            view.Workspace.Modes.SwitchMode(EditorMode.FaceEdit);

            foreach ((string name, string? tool, bool isStroke, long limit) in s_uses)
            {
                if (tool is not null)
                    view.Choose(tool);

                // The first search after a change of the room makes the lookup: at the press, or at the first move.
                view.Room.BuildGeometry();

                long start = Stopwatch.GetTimestamp();

                Measure(view, isStroke, moves: 2);

                TimeSpan first = Stopwatch.GetElapsedTime(start);
                (long bytes, TimeSpan time) = Enumerable.Range(0, Rounds).Select(_ => Measure(view, isStroke, Moves)).Aggregate(static (best, next) => (Math.Min(best.Bytes, next.Bytes), best.Time < next.Time ? best.Time : next.Time));

                Console.WriteLine($"COST {view.Room.Added?.Faces.Count ?? 0} faces, {name}: {bytes / Moves} bytes, {time.TotalMicroseconds / Moves:0.0} us; with the lookup {first.TotalMilliseconds:0.0} ms");
                Assert.IsTrue(bytes / Moves <= limit, $"{name}: {bytes / Moves} bytes, and the most is {limit}.");
            }
        });
    }

    private static (long Bytes, TimeSpan Time) Measure(TestView view, bool isStroke, int moves)
    {
        nint[] places = [At(view.Panel, view.Room, 3, 3), At(view.Panel, view.Room, 6, 5)];

        if (isStroke)
            Send(view.Panel, LeftDown, 1, places[1]);

        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();

        for (int move = 0; move < moves; move++)
            Send(view.Panel, MouseMove, isStroke ? 1 : 0, places[move % 2]);

        TimeSpan time = Stopwatch.GetElapsedTime(start);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

        if (isStroke)
        {
            Send(view.Panel, LeftUp, 0, places[1]);
            view.WaitForWork();
        }

        return (bytes, time);
    }

    private static AddedFaceGroup CreateGrid(int parts, bool coversFace)
    {
        IEnumerable<int> steps = Enumerable.Range(0, parts + 1);
        AddedFaceCorner[] corners = [.. from up in steps from along in steps select new AddedFaceCorner((ushort)(along * 1024 / parts), (ushort)(up * 1024 / parts)) { OffsetY = 40 }];
        AddedFacePolygon[] faces = [.. from up in steps.Skip(1) from along in steps.Skip(1) select CreateSquare((up * (parts + 1)) + along)];

        return new AddedFaceGroup("test.grid", new AddedFaceTarget(SectorFace.Floor), [.. corners], [.. faces]) { CoversFace = coversFace };

        AddedFacePolygon CreateSquare(int last)
            => new((ushort)(last - 1), (ushort)last, (ushort)(last - parts - 1), (ushort)(last - parts - 2));
    }

    private static async Task ReadAsync(ToolStroke stroke)
    {
        await foreach (ToolPoint _ in stroke.ReadAllAsync())
        {
        }
    }
}
