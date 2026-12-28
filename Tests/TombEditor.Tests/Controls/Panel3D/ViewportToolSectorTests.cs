using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Numerics;
using TestSupport;
using TombEditor.Extensions;
using TombEditor.Tests.ExtensionHosting;
using TombLib.LevelData;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// Tools of extensions that change sectors: a stroke is one undo step whatever it changes, and Escape takes all of it back.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportToolSectorTests
{
    private const int Click = 256;

    private static readonly Dictionary<string, (ToolShape? Shape, Func<ToolPoint, Services, IEnumerable<ChangeSector>> Change)> s_tools = new()
    {
        ["Raise"] = (new SectorPatch(2, 3), static (point, services) => Raise(point, services)),
        ["PaintFloors"] = (new FloorBrush(700.0f), PaintFloors),
        ["PaintFaces"] = (null, static (point, services) => [new ChangeSector(point.Room, point.SectorX, point.SectorZ) { Textures = [new FaceTexture(point.Face!, services.Picks.Texture)] }]),
        ["BuildSteps"] = (new SectorPatch(2, 2), static (point, services) => Raise(point, services).Select(change => change with
        {
            Textures = [.. new[] { LevelFace.Floor, LevelFace.Wall(SectorSide.North, WallPart.BelowFloor), LevelFace.Wall(SectorSide.West, WallPart.BelowFloor) }.Select(face => new FaceTexture(face, services.Picks.Texture))]
        }))
    };

    public static IEnumerable<object[]> Ways
        => s_tools.Keys.SelectMany(static name => new[] { new object[] { name, false }, [name, true] });

    [TestMethod]
    [Timeout(Patience)]
    [DynamicData(nameof(Ways))]
    public void AStrokeOverSectors_IsOneStep_AndEscapeTakesItBack(string name, bool isCancelled)
    {
        List<LevelEditOutcome> outcomes = [];
        Services? services = null;

        LevelTool tool = Tool(name, async stroke =>
        {
            await foreach (ToolPoint point in stroke.ReadAllAsync())
                outcomes.Add(await services!.Edits.ApplyAsync(new LevelEdit("Sectors", [.. s_tools[name].Change(point, services)])));

            if (isCancelled)
                await Task.Delay(Timeout.Infinite, stroke.CancellationToken);
        }) with { Shape = s_tools[name].Shape };

        WithTools([tool], view =>
        {
            IServiceProvider provider = view.Rig.Provider;

            services = new Services(provider.GetRequiredService<IOpenLevel>(), provider.GetForExtension<ILevelEdits>(), provider.GetRequiredService<ILevelPicks>());

            string before = view.Save();
            string drawnBefore = Draw(view);

            // Back over what the stroke has changed already, too.
            view.Choose(tool);
            view.Press(2, 2);
            view.Move(4, 2);
            view.Move(4, 5);
            view.Move(2, 2);

            if (!isCancelled)
            {
                view.Release(2, 2);
                view.WaitForWork();
            }

            view.WaitUntil(() => outcomes.Count == 4, "An edit for each point.");
            Assert.IsTrue(outcomes.All(static outcome => outcome.Kind == LevelEditOutcomeKind.Applied || outcome.Kind == LevelEditOutcomeKind.Unchanged), string.Join("\n", outcomes));
            Assert.IsTrue(outcomes.Count(static outcome => outcome.Kind == LevelEditOutcomeKind.Applied) >= 3, string.Join("\n", outcomes));

            string after = view.Save();
            string drawnAfter = Draw(view);

            Assert.AreNotEqual(before, after);
            Assert.AreNotEqual(drawnBefore, drawnAfter);

            if (isCancelled)
            {
                view.Rig.Host.RunAsync(new CommandRunRequest("CancelAnyAction")).GetAwaiter().GetResult();
                AssertIsBack("Escape");
                view.Release(2, 2);
                view.WaitForWork();
                AssertIsBack("The end of the work");
            }
            else
            {
                Assert.AreEqual(name, view.Workspace.Undo.Bridge.NextUndoDescription);
                view.Workspace.Undo.Undo();
                AssertIsBack("Undo");
                view.Workspace.Undo.Redo();

                // As after the work by hand, a redo can bring the textures of a sector back in another order.
                Assert.IsTrue(drawnAfter == Draw(view), "Redo");
                Assert.AreEqual(after.Length, view.Save().Length);
                view.Workspace.Undo.Undo();
                AssertIsBack("The second undo");
            }

            Assert.IsFalse(view.Workspace.Undo.UndoPossible);
            Assert.AreEqual(0, view.Errors.Count, string.Join(" ", view.Errors));

            void AssertIsBack(string message)
            {
                Assert.IsTrue(before == view.Save(), message);
                Assert.IsTrue(drawnBefore == Draw(view), message);
            }
        });
    }

    // The patch can lie on the outer wall, which this tool leaves alone.
    private static IEnumerable<ChangeSector> Raise(ToolPoint point, Services services)
    {
        SectorArea area = point.Area!.Value;
        RoomSectors sectors = services.Level.ReadSectors(point.Room)!;

        return sectors.Sectors
            .Where(sector => sector.Kind != LevelSectorKind.Border && sector.X >= area.X && sector.X < area.X + area.Width && sector.Z >= area.Z && sector.Z < area.Z + area.Length)
            .Select(sector => new ChangeSector(point.Room, sector.X, sector.Z)
            {
                Floor = new SurfaceChange
                {
                    Heights = new CornerHeights(sector.Floor.Heights.NorthWest + Click, sector.Floor.Heights.NorthEast + Click, sector.Floor.Heights.SouthEast + Click, sector.Floor.Heights.SouthWest + Click)
                }
            });
    }

    // The sectors whose middle is under the brush.
    private static IEnumerable<ChangeSector> PaintFloors(ToolPoint point, Services services)
    {
        var place = new Vector2(point.PositionInRoom.X, point.PositionInRoom.Z);

        return services.Level.ReadSectors(point.Room)!.Sectors
            .Where(sector => Vector2.Distance(new Vector2(sector.X + 0.5f, sector.Z + 0.5f) * Level.SectorSizeUnit, place) < 700.0f)
            .Select(sector => new ChangeSector(point.Room, sector.X, sector.Z) { Textures = [new FaceTexture(point.Face!, services.Picks.Texture)] });
    }

    private static string Draw(TestView view)
        => string.Join('\n', view.Workspace.Level.ExistingRooms.Select(SectorEditRig.Draw));

    private sealed record Services(IOpenLevel Level, ILevelEdits Edits, ILevelPicks Picks);
}
