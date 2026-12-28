using TombEditor.Extensions;
using TombLib.LevelData;
using static TombEditor.Tests.ExtensionHosting.RoomEditRig;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// A stroke that changes sectors, rooms, portals, triggers and objects by turns.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class RoomStrokeTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TombEngine, false)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void AStrokeOfAllKindsOfChanges_IsOneStep_AndACancelTakesItBack(TRVersion.Game version, bool isCancelled)
    {
        using var rig = new RoomEditRig(version);
        var made = RoomId.CreateNew();
        string before = Show(rig);
        var stroke = new GuidedStroke(rig.Base);

        foreach (LevelChange[] changes in MakeEdits(rig, made))
        {
            LevelEditOutcome outcome = stroke.Apply(changes);

            Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, $"{changes[0]} {outcome.Reason}");
        }

        string after = Show(rig);

        if (isCancelled)
        {
            stroke.Strokes.CancelAll();
            stroke.End();
            SectorEditRig.AssertSame(before, Show(rig), "cancelled");
            Assert.IsFalse(rig.Undo.UndoPossible);
            Assert.AreEqual(LevelEditOutcomeKind.Refused, rig.Apply(new ChangeRoom(made) { Name = "Gone" }).Kind);
            Assert.AreEqual(LevelEditOutcomeKind.Applied, rig.Apply(new ChangePortal(rig.IdOf(rig.Door)) { Opacity = LevelPortalOpacity.TraversableFaces }).Kind, "What came back has its id.");
            return;
        }

        stroke.End();

        for (int i = 0; i < 2; i++)
        {
            rig.Undo.Undo();
            SectorEditRig.AssertSame(before, Show(rig), "undone");
            Assert.IsFalse(rig.Undo.UndoPossible);
            rig.Undo.Redo();
            SectorEditRig.AssertSame(after, Show(rig), "done again");
        }

        Assert.AreEqual(Describe(rig.Level), rig.SaveAndLoad());
    }

    // The sectors of the hall change before and after each new size, so an old copy of them would show.
    private static LevelChange[][] MakeEdits(RoomEditRig rig, RoomId made)
    {
        RoomId hall = rig.IdOf(rig.Hall);
        RoomId cellar = rig.IdOf(rig.Cellar);
        var flipped = RoomId.CreateNew();
        var trigger = ObjectId.CreateNew();
        var hatch = ObjectId.CreateNew();
        var lamp = ObjectId.CreateNew();

        return
        [
            [Raise(hall, 15, 15, 256)],
            [Raise(hall, 16, 15, 512)],
            [new AddTrigger(hall, new SectorArea(14, 14, 3, 3), new LevelTrigger { Target = rig.IdOf(rig.Bear) }) { Id = trigger }],
            [Raise(hall, 15, 16, 256)],
            [new ResizeRoom(hall, new SectorArea(0, 0, 16, 16)) { WithPortals = true, WithTriggers = true }],
            [Raise(hall, 14, 14, 768)],
            [Raise(hall, 13, 14, 768)],
            [new ChangeTrigger(trigger) { Area = new SectorArea(2, 2, 2, 2) }],
            [new AddPortal(hall, PortalSide.Floor, new SectorArea(9, 9, 2, 2), cellar) { Id = hatch }],
            [new ResizeRoom(hall, new SectorArea(-1, -1, 20, 20)) { WithPortals = true, WithTriggers = true, Fill = LevelSectorKind.Floor }],
            [Raise(hall, 18, 18, 768), Raise(cellar, 2, 2, 256)],
            [new ChangePortal(hatch) { Opacity = LevelPortalOpacity.TraversableFaces }],
            [new AddFlipRoom(hall, 4) { Id = flipped }],
            [Raise(flipped, 5, 5, 1024)],
            [Raise(hall, 5, 5, 256)],
            [new AddRoom(From(rig.Hall, 60, 0, 0), 6, 6, 1024) { Id = made }],
            [Raise(made, 2, 2, 256)],
            [Raise(made, 3, 2, 256)],
            [new AddObject(LevelObjectKind.Light, made, From(rig.Hall, 62, 100, 2)) { Id = lamp }],
            [new ChangeObject(lamp) { Room = hall, Position = From(rig.Hall, 3, 200, 3) }],
            [new MoveRoom(made, From(rig.Hall, 70, 256, 0))],
            [Raise(made, 4, 2, 256)],
            [new DeleteRoom(made)],
            [new DeleteRoom(rig.IdOf(rig.Loft)) { WithPortals = true, WithTriggers = true }],
            [new DeleteFlipRoom(hall) { WithTriggers = true }],
            [Raise(hall, 6, 6, 256)],
            [new DeleteObject(rig.IdOf(rig.Bear))]
        ];
    }

    private static ChangeSector Raise(RoomId room, int x, int z, int height)
        => new(room, x, z) { Floor = new SurfaceChange { Heights = new CornerHeights(height) } };

    // The faces of a room can be those of its last build, which is not always after the last change beside it.
    private static string Show(RoomEditRig rig)
    {
        rig.Sectors.Rebuild();
        return rig.Show();
    }
}
