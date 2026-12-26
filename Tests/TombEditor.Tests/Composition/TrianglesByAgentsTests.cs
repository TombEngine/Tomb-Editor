using System.Text.Json;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Composition;

/// <summary>
/// Agents make no triangles in a level whose builder ticked the box for square floors and ceilings, and none in the games without triangles: every command that could make one refuses it and
/// changes nothing, and <c>allowTriangles</c> lets one run make them and lists them. The commands of the window make every shape, as before.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TrianglesByAgentsTests
{
    private const string Sector = "\"room\": 0, \"area\": {\"x0\": 6, \"z0\": 2, \"x1\": 6, \"z1\": 2}";
    private const string Area = "\"room\": 0, \"area\": {\"x0\": 6, \"z0\": 2, \"x1\": 7, \"z1\": 3}";

    private static readonly (string Name, string Id, string Arguments, Action<Room>? Prepare)[] s_triangles =
    [
        ("a raised corner", SectorCommandIds.Raise, "{" + Sector + ", \"amount\": 256, \"arrow\": \"cornerNW\"}", null),
        ("a smooth raise", SectorCommandIds.Raise, "{" + Sector + ", \"amount\": 512, \"smooth\": true}", null),
        ("a random floor", SectorCommandIds.Randomize, "{" + Area + ", \"surface\": \"floor\", \"direction\": \"up\", \"sharp\": true, \"seed\": 1}", null),
        ("a slope that is rounded to clicks", SectorCommandIds.Realign, "{" + Sector + ", \"surface\": \"floor\"}", static room => SetFloor(room, 100, 200, 100, 0)),
        ("a smoothed area beside a block", SectorCommandIds.Smooth, "{" + Sector + ", \"surface\": \"floor\"}", static room => room.Sectors[7, 3].Floor.SetHeight(1024)),
        ("a diagonal step on a slope", SectorCommandIds.SetDiagonal, "{" + Sector + ", \"target\": \"floorStep\"}", static room => SetFloor(room, 256, 256, 0, 0)),
        ("a diagonal wall", SectorCommandIds.SetDiagonal, "{" + Sector + ", \"target\": \"wall\"}", null),
        ("a floor under a wall that was uneven", SectorCommandIds.SetKind, "{" + Sector + ", \"kind\": \"floor\"}", static room =>
        {
            SetFloor(room, 256, 0, 0, 0);
            room.Sectors[6, 2].Type = SectorType.Wall;
        }),
        ("a diagonal wall of a blueprint", BlueprintCommandIds.Build, "{\"room\": 0, \"blueprint\": \"plan\\nz\\\\x 6 7\\n2 F .\"}", null),
        ("a new room with a diagonal wall", BlueprintCommandIds.Build, "{\"x\": 60, \"z\": 60, \"blueprint\": \"plan\\nz\\\\x 0 1 2\\n2 # # #\\n1 # F #\\n0 # # #\"}", null)
    ];

    private static readonly (string Name, string Id, string Arguments, Action<Room>? Prepare)[] s_squares =
    [
        ("a raised floor", SectorCommandIds.Raise, "{" + Area + ", \"amount\": 256}", null),
        ("a slope", SectorCommandIds.Raise, "{" + Area + ", \"amount\": 256, \"arrow\": \"edgeN\"}", null),
        ("a wall", SectorCommandIds.SetKind, "{" + Area + ", \"kind\": \"wall\"}", null),
        ("a flat floor that is split for its textures", SectorCommandIds.SetDiagonal, "{" + Sector + ", \"target\": \"floorStep\"}", null),
        ("detached halves that still make one plane", SectorCommandIds.DetachHalves, "{" + Sector + ", \"surface\": \"floor\"}", null),
        ("a triangle that was there", SectorCommandIds.Raise, "{" + Sector + ", \"amount\": 256, \"arrow\": \"cornerNW\"}", static room => SetFloor(room, 0, 256, 0, 0)),
        ("a triangle made square", SectorCommandIds.Flatten, "{" + Sector + ", \"surface\": \"floor\"}", static room => SetFloor(room, 256, 0, 0, 0)),
        ("a blueprint without diagonal walls", BlueprintCommandIds.Build, "{\"room\": 0, \"blueprint\": \"floor\\nz\\\\x 6 7\\n2 2 0>2\"}", null)
    ];

    [TestMethod]
    public void WhatMakesATriangleIsRefused_AndChangesNothing()
    {
        foreach ((string name, string id, string arguments, Action<Room>? prepare) in s_triangles)
        {
            WithWorkspace(FixtureKind.Tr2, prepare, workspace => Refused(workspace, name, id, arguments, "TR2 has no triangles"));
            WithWorkspace(FixtureKind.TombEngine, prepare, workspace =>
            {
                workspace.Level.Settings.OnlySquareSurfaces = true;
                Refused(workspace, name, id, arguments, "The builder ticked the box");
            });
        }
    }

    [TestMethod]
    public void OneRunMayMakeThemWhenItIsTold_AndListsThem()
    {
        foreach ((string name, string id, string arguments, Action<Room>? prepare) in s_triangles)
        {
            WithWorkspace(FixtureKind.Tr2, prepare, workspace =>
            {
                JsonElement answer = Completes(workspace, name, id, arguments[..^1] + ", \"allowTriangles\": true}");
                JsonElement made = answer.GetProperty("newTriangles");

                Assert.IsTrue(made.GetArrayLength() > 0, name);

                foreach (JsonElement place in made.EnumerateArray())
                {
                    Room room = workspace.Level.Rooms[place.GetProperty("room").GetInt32()]!;
                    Sector sector = room.Sectors[place.GetProperty("x").GetInt32(), place.GetProperty("z").GetInt32()];

                    Assert.IsTrue(sector.IsDiagonalWall || !(place.GetProperty("surface").GetString() == "floor" ? sector.Floor : sector.Ceiling).IsQuad, name);
                }

                Refused(workspace, name, SectorCommandIds.Raise, "{\"room\": 0, \"area\": {\"x0\": 8, \"z0\": 3, \"x1\": 8, \"z1\": 3}, \"amount\": 256, \"arrow\": \"cornerNW\"}", "TR2 has no triangles");
            });
        }
    }

    [TestMethod]
    public void WhatIsSquareOrWasATriangleNeedsNoArgument()
    {
        foreach ((string name, string id, string arguments, Action<Room>? prepare) in s_squares)
        {
            WithWorkspace(FixtureKind.Tr2, prepare, workspace =>
            {
                JsonElement answer = Completes(workspace, name, id, arguments);

                Assert.AreEqual(JsonValueKind.Null, answer.GetProperty("newTriangles").ValueKind, name);
            });
        }
    }

    [TestMethod]
    public void WithoutTheBox_AnEngineWithTrianglesTakesThem()
    {
        foreach ((string name, string id, string arguments, Action<Room>? prepare) in s_triangles)
            WithWorkspace(FixtureKind.TombEngine, prepare, workspace => Completes(workspace, name, id, arguments));
    }

    [TestMethod]
    public void AGhostBlockThatMakesATriangleOfTheCollisionIsRefusedAsWell()
        => WithWorkspace(FixtureKind.TombEngine, null, static workspace =>
        {
            Room room = workspace.Level.Rooms[0]!;
            var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(6, 2) };

            room.AddObject(workspace.Level, ghostBlock);
            workspace.Level.Settings.OnlySquareSurfaces = true;

            ObjectResult described = workspace.Get<ObjectLookup>().Describe(ghostBlock);
            string target = $"{{\"target\": {{\"room\": 0, \"index\": {described.Object.Index}, \"fingerprint\": \"{described.Fingerprint}\"}}, ";

            Refused(workspace, "one corner", ObjectsCommandIds.Edit, target + "\"floorCorners\": {\"xnZp\": 256}}", "The builder ticked the box");
            Refused(workspace, "a diagonal step", ObjectsCommandIds.Edit, target + "\"ceilingSplit\": \"xnZp\", \"ceilingStepHalf\": {\"atLowXEnd\": 256, \"atHighXEnd\": 256}}", "The builder ticked the box");
            Refused(workspace, "a wall half", ObjectsCommandIds.Edit, target + "\"floorSplit\": \"xnZp\", \"wallHalf\": true}", "The builder ticked the box");

            JsonElement slope = Completes(workspace, "a slope", ObjectsCommandIds.Edit, target + "\"floorCorners\": {\"xnZp\": 256, \"xpZp\": 256}}");
            JsonElement wall = Completes(workspace, "a wall half that the user asked for", ObjectsCommandIds.Edit, target + "\"floorSplit\": \"xnZp\", \"wallHalf\": true, \"allowTriangles\": true}");

            Assert.IsFalse(slope.TryGetProperty("newTriangles", out _));
            Assert.AreEqual(2, wall.GetProperty("newTriangles").GetArrayLength(), "The floor and the ceiling.");
            Assert.IsTrue(ghostBlock.HasWallHalf);
        });

    [TestMethod]
    public void TheUserIsNeverLimited()
        => WithWorkspace(FixtureKind.Tr2, null, static workspace =>
        {
            workspace.Level.Settings.OnlySquareSurfaces = true;
            workspace.Get<UserSectorServices>().SetDiagonal(new SetDiagonalArguments(0, new SectorRect(6, 2, 6, 2), DiagonalTarget.Wall));

            Assert.IsTrue(workspace.Level.Rooms[0]!.Sectors[6, 2].IsDiagonalWall);
        });

    private static void Refused(Workspace workspace, string name, string id, string arguments, string reason)
    {
        string before = Dump(workspace);
        int steps = Steps(workspace);
        CommandRunResult run = HostRuns.Run(workspace, id, arguments, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Unavailable, run.Outcome, name + ": " + run.Message);
        StringAssert.Contains(run.Message, reason, name);
        StringAssert.Contains(run.Message, "allowTriangles", name);
        Assert.AreEqual(before, Dump(workspace), name + " changed nothing.");
        Assert.AreEqual(steps, Steps(workspace), name + " made no step.");
    }

    private static JsonElement Completes(Workspace workspace, string name, string id, string arguments)
    {
        CommandRunResult run = HostRuns.Run(workspace, id, arguments, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, name + ": " + run.Message);

        return run.ReadValue<JsonElement>();
    }

    private static void SetFloor(Room room, int xnZp, int xpZp, int xpZn, int xnZn)
    {
        ref TombLib.LevelData.SectorStructs.SectorSurface floor = ref room.Sectors[6, 2].Floor;

        (floor.XnZp, floor.XpZp, floor.XpZn, floor.XnZn) = (xnZp, xpZp, xpZn, xnZn);
    }

    private static string Dump(Workspace workspace)
        => LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState);

    private static int Steps(Workspace workspace)
        => workspace.Undo.Bridge.History.UndoDescriptions.Count;

    private static void WithWorkspace(FixtureKind kind, Action<Room>? prepare, Action<Workspace> body)
        => StaWorker.Run("A test of the triangles of agents", () =>
        {
            using var guard = new WindowCreationGuard();

            (Workspace workspace, _) = FixtureWorkspace.Create(kind);

            using (workspace)
            {
                prepare?.Invoke(workspace.Level.Rooms[0]!);
                body(workspace);
            }

            return 0;
        });
}
