using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Features.Panel3D.ObjectBrush;

/// <summary>Where the strokes of the object brush reach: the spacing of the objects, the selected sectors and the rooms next to the current one. The brush picks its places at random, so most tests ask for what holds for each of them.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ObjectBrushStrokeTests
{
    private const float Sector = Level.SectorSizeUnit;

    private static readonly WadStatic s_item = new(new WadStaticId(3));

    // The east border of the hall is the first column of the annex behind its portal; the middle of that portal.
    private static readonly Vector3 s_wallPortal = new(9.5f * Sector, 0.0f, 3.5f * Sector);

    [TestMethod]
    [DataRow(512.0f, 1024.0f, 0.0f, false, 1024.0f, DisplayName = "The item is longer than the radius")]
    [DataRow(512.0f, 1024.0f, 0.0f, true, 512.0f, DisplayName = "The item is turned, so its width counts")]
    [DataRow(1536.0f, 1024.0f, 0.0f, false, 1536.0f, DisplayName = "The radius is longer than the item")]
    [DataRow(512.0f, 1024.0f, 90.0f, false, 1024.0f, DisplayName = "The stroke goes east")]
    public void TheLineAndThePencilKeepTheLengthOfTheItemBetweenTheObjects(float radius, float length, float rotation, bool orthogonal, float spacing)
    {
        using Workspace workspace = Open(EditorToolType.Pencil, radius, density: 1.0f);
        var mesh = new WadMesh { BoundingBox = new BoundingBox(new Vector3(-128.0f), new Vector3(128.0f)) };

        workspace.Picks.ChooseItems([new WadStatic(s_item.Id) { Mesh = mesh, CollisionBox = new BoundingBox(new Vector3(-128.0f, 0.0f, length * -0.5f), new Vector3(128.0f, 256.0f, length * 0.5f)) }]);
        Set(workspace, UiStateSettings.ObjectBrushRotation, rotation);
        Set(workspace, UiStateSettings.ObjectBrushOrthogonal, orthogonal);
        Set(workspace, UiStateSettings.ObjectBrushFitToGround, false);

        ObjectBrushStroke stroke = workspace.Get<ObjectBrushEdits>().CreateStroke(new BrushDirection());
        Room hall = workspace.Room;
        Vector3 start = new(4.5f * Sector, 0.0f, 5.5f * Sector);
        Vector3 forward = rotation == 0.0f ? Vector3.UnitZ : Vector3.UnitX;
        List<PositionBasedObjectInstance> before = [.. hall.Objects];

        Assert.AreEqual(spacing, workspace.Get<ObjectBrushPlacement>().GetLineSpacing(ObjectBrushSettings.Read(workspace.Settings)));

        stroke.Begin(hall, start);
        stroke.MoveTo(hall, start + forward * (spacing - 8.0f));
        Assert.AreEqual(1, hall.Objects.Except(before).Count(), "The next object would be too near.");
        stroke.MoveTo(hall, start + forward * spacing * 2.0f);
        stroke.End();

        CollectionAssert.AreEqual(new[] { start, start + forward * spacing * 2.0f }, hall.Objects.Except(before).Select(static placed => placed.Position).ToArray());

        workspace.Undo.Undo();
        Assert.AreEqual(0, hall.Objects.Except(before).Count(), "A stroke is one undo step.");
    }

    [TestMethod]
    [DataRow(EditorToolType.Pencil)]
    [DataRow(EditorToolType.Brush)]
    public void AMoveShorterThanTheRadiusPlacesNothing(EditorToolType tool)
    {
        using Workspace workspace = Open(tool, radius: Sector, density: 4.0f);
        ObjectBrushStroke stroke = workspace.Get<ObjectBrushEdits>().CreateStroke(new BrushDirection());
        Vector3 start = new(4.5f * Sector, 0.0f, 5.5f * Sector);

        stroke.Begin(workspace.Room, start);

        int placed = workspace.Room.Objects.Count;

        Assert.IsFalse(stroke.MoveTo(workspace.Room, start + Vector3.UnitX * (Sector - 1.0f)));
        Assert.AreEqual(placed, workspace.Room.Objects.Count);
        Assert.IsTrue(stroke.MoveTo(workspace.Room, start + Vector3.UnitX * Sector));
        stroke.End();
    }

    [TestMethod]
    public void TheBrushPlacesNoMoreThanTheDensityAsksFor_AndKeepsHalfACellBetweenTheObjects()
    {
        using Workspace workspace = Open(EditorToolType.Brush, radius: 2.0f * Sector, density: 2.0f);
        Vector3 center = new(6.0f * Sector, 0.0f, 6.0f * Sector);
        List<PositionBasedObjectInstance> before = [.. workspace.Room.Objects];

        for (int press = 0; press < 5; press++)
            Press(workspace, center);

        List<PositionBasedObjectInstance> placed = [.. workspace.Room.Objects.Except(before)];

        Assert.IsTrue(placed.Count > 0 && placed.Count <= BrushArea.GetObjectCount(2.0f * Sector, 2.0f, ObjectBrushShape.Circle), $"{placed.Count} objects.");
        Assert.IsTrue(placed.TrueForAll(item => Vector3.Distance(item.Position, center) <= 2.0f * Sector));
        AssertSpacing(placed, 2.0f);
    }

    [TestMethod]
    [DataRow(EditorToolType.Brush)]
    [DataRow(EditorToolType.Fill)]
    public void TheSameRandomSourceGivesTheSameObjects(EditorToolType tool)
    {
        List<(Vector3, float)> first = Place(7);

        Assert.IsTrue(first.Count > 3, $"{first.Count} objects.");
        CollectionAssert.AreEqual(first, Place(7));
        CollectionAssert.AreNotEqual(first, Place(8));

        List<(Vector3, float)> Place(int seed)
        {
            using ServiceProvider services = new ServiceCollection().AddSingleton(TestSettings.Create()).AddSingleton(new Random(seed)).AddTombEditorState().BuildServiceProvider();
            using Workspace workspace = Use(new Workspace(services, FixtureLevel.CreateLevel().Level), tool, radius: 2.0f * Sector, density: 2.0f);

            Set(workspace, UiStateSettings.ObjectBrushRandomizeRotation, true);

            List<PositionBasedObjectInstance> before = [.. workspace.Room.Objects];

            if (tool == EditorToolType.Fill)
                workspace.Get<ObjectBrushEdits>().Fill(workspace.Room, new BrushDirection());
            else
                Press(workspace, new Vector3(6.0f * Sector, 0.0f, 6.0f * Sector));

            return [.. workspace.Room.Objects.Except(before).Select(static item => (item.Position, ((IRotateableY)item).RotationY))];
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheFillStaysInTheSelection_OrInTheInsideOfTheRoom_AndIsOneUndoStep(bool selects)
    {
        using Workspace workspace = Open(EditorToolType.Fill, radius: Sector, density: 4.0f);
        SectorRegion region = selects ? SectorRegion.FromRectangles([new RectangleInt2(5, 5, 6, 6), new RectangleInt2(8, 7, 8, 8)]) : new RectangleInt2(1, 1, 8, 8);
        List<PositionBasedObjectInstance> before = [.. workspace.Room.Objects];

        if (selects)
            workspace.Selection.SelectSectors(new SectorSelection { Region = region });

        workspace.Get<ObjectBrushEdits>().Fill(workspace.Room, new BrushDirection());

        List<PositionBasedObjectInstance> placed = [.. workspace.Room.Objects.Except(before)];

        Assert.IsTrue(placed.Count > region.Count, $"{placed.Count} objects in {region.Count} sectors.");
        Assert.IsTrue(placed.TrueForAll(item => region.Contains(SectorOf(item))));
        AssertSpacing(placed, 4.0f);

        workspace.Undo.Undo();
        CollectionAssert.AreEqual(before, workspace.Room.Objects.ToList());
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheBrushReachesTheNextRoomOnlyWithTheOption(bool adjacent)
    {
        using Workspace workspace = Open(EditorToolType.Pencil, radius: Sector, density: 1.0f, adjacent);
        (Room hall, Room annex, Room upper) = (workspace.Level.Rooms[FixtureLevel.HallSlot]!, workspace.Level.Rooms[FixtureLevel.AnnexSlot]!, workspace.Level.Rooms[FixtureLevel.UpperSlot]!);
        int inHall = hall.Objects.Count;
        int inAnnex = annex.Objects.Count;

        Press(workspace, s_wallPortal);
        Assert.AreEqual(inAnnex + (adjacent ? 1 : 0), annex.Objects.Count, "Behind the wall portal.");

        // The room above the hall has the portal in its floor, so what is placed there falls to the floor of the hall.
        workspace.Selection.SelectRooms([upper]);
        workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(2, 4, 2, 4) });

        int inUpper = upper.Objects.Count;

        Press(workspace, upper.WorldPos + new Vector3(2.5f * Sector, 0.0f, 4.5f * Sector));
        Assert.AreEqual(inHall + (adjacent ? 1 : 0), hall.Objects.Count, "Below the floor portal.");
        Assert.AreEqual(inUpper, upper.Objects.Count);
    }

    [TestMethod]
    [DataRow(EditorToolType.Brush, true)]
    [DataRow(EditorToolType.Brush, false)]
    [DataRow(EditorToolType.Pencil, true)]
    [DataRow(EditorToolType.Pencil, false)]
    [DataRow(EditorToolType.Eraser, true)]
    [DataRow(EditorToolType.Eraser, false)]
    [DataRow(EditorToolType.ObjectSelection, true)]
    [DataRow(EditorToolType.ObjectSelection, false)]
    [DataRow(EditorToolType.Fill, true)]
    [DataRow(EditorToolType.Fill, false)]
    public void TheSelectedSectorsHoldTheBrushInTheNextRoomToo(EditorToolType tool, bool selectsThePortal)
    {
        using Workspace workspace = Open(tool, radius: 2.0f * Sector, density: 8.0f, adjacent: true);
        (Room hall, Room annex) = (workspace.Room, workspace.Level.Rooms[FixtureLevel.AnnexSlot]!);

        // The sectors far from the portal have the numbers in the hall that the sectors behind the portal have in the annex.
        RectangleInt2 selected = selectsThePortal ? new RectangleInt2(8, 2, 9, 4) : new RectangleInt2(1, 2, 3, 4);

        if (tool is EditorToolType.Eraser or EditorToolType.ObjectSelection)
        {
            foreach (int z in new[] { 1, 2, 3, 4, 5 })
            {
                hall.AddObject(workspace.Level, new StaticInstance { WadObjectId = s_item.Id, Position = new Vector3(8.5f * Sector, 0.0f, (z + 0.5f) * Sector) });

                foreach (int x in new[] { 1, 2, 3 })
                    annex.AddObject(workspace.Level, new StaticInstance { WadObjectId = s_item.Id, Position = new Vector3((x + 0.5f) * Sector, 0.0f, (z + 0.5f) * Sector) });
            }
        }

        Dictionary<PositionBasedObjectInstance, Room> before = Objects();

        workspace.Selection.SelectSectors(new SectorSelection { Region = selected });

        if (tool == EditorToolType.Fill)
            workspace.Get<ObjectBrushEdits>().Fill(hall, new BrushDirection());
        else
            Press(workspace, s_wallPortal);

        Dictionary<PositionBasedObjectInstance, Room> after = Objects();
        IEnumerable<PositionBasedObjectInstance> selection = workspace.Selection.Object is ObjectGroup group ? group : [.. new[] { workspace.Selection.Object }.OfType<PositionBasedObjectInstance>()];
        List<(Room Room, VectorInt2 Sector)> touched = tool == EditorToolType.ObjectSelection
            ? [.. selection.Select(static item => (item.Room, SectorOf(item)))]
            : [.. before.Concat(after).Where(entry => before.ContainsKey(entry.Key) != after.ContainsKey(entry.Key)).Select(static entry => (entry.Value, SectorOf(entry.Key)))];

        foreach ((Room room, VectorInt2 sector) in touched)
            Assert.IsTrue(selected.Contains(sector + room.SectorPos - hall.SectorPos), $"Sector {sector} of {room.Name} is not selected.");

        Assert.AreEqual(selectsThePortal, touched.Exists(entry => entry.Room == annex), "In the next room.");

        Dictionary<PositionBasedObjectInstance, Room> Objects()
            => workspace.Level.ExistingRooms.SelectMany(static room => room.Objects).ToDictionary(static item => item, static item => item.Room);
    }

    private static Workspace Open(EditorToolType tool, float radius, float density, bool adjacent = false)
    {
        CatalogSetup.EnsureLoaded();

        return Use(new Workspace(TestSettings.Create(), FixtureLevel.CreateLevel().Level), tool, radius, density, adjacent);
    }

    private static Workspace Use(Workspace workspace, EditorToolType tool, float radius, float density, bool adjacent = false)
    {
        workspace.Selection.SelectRooms([workspace.Level.Rooms[FixtureLevel.HallSlot]!]);
        Set(workspace, UiStateSettings.ObjectBrushRadius, radius);
        Set(workspace, UiStateSettings.ObjectBrushDensity, density);
        Set(workspace, UiStateSettings.ObjectBrushRandomizeRotation, false);
        Set(workspace, UiStateSettings.ObjectBrushPlaceInAdjacentRooms, adjacent);
        workspace.Picks.ChooseItems([s_item]);
        workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);
        workspace.Modes.SelectTool(new EditorTool { Tool = tool });
        workspace.Undo.ClearAll();

        return workspace;
    }

    private static void Press(Workspace workspace, Vector3 position)
    {
        ObjectBrushStroke stroke = workspace.Get<ObjectBrushEdits>().CreateStroke(new BrushDirection());

        stroke.Begin(workspace.Room, position);
        stroke.End();
    }

    private static void AssertSpacing(List<PositionBasedObjectInstance> placed, float density)
    {
        float distance = Sector / MathF.Sqrt(density) * 0.5f;

        for (int first = 0; first < placed.Count; first++)
        {
            for (int second = first + 1; second < placed.Count; second++)
            {
                Vector3 between = placed[first].Position - placed[second].Position;

                Assert.IsTrue(new Vector2(between.X, between.Z).Length() >= distance - 0.1f, $"Two objects are {between.Length()} apart.");
            }
        }
    }

    private static VectorInt2 SectorOf(PositionBasedObjectInstance item)
        => new((int)(item.Position.X / Sector), (int)(item.Position.Z / Sector));

    private static void Set<T>(Workspace workspace, TombLib.Workbench.Settings.SettingDescriptor<T> setting, T value)
        => workspace.Settings.SetAsync(setting, value).Wait();
}
