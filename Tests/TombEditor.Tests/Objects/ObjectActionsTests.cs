using System.Numerics;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.QuickItemGroup;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Statistics;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;

namespace TombEditor.Tests.Objects;

/// <summary>
/// The actions that place, delete, select, find and copy objects: what each tells and refuses, what it selects, and the undo steps and the names that it makes.
/// </summary>
/// <remarks>The goldens are the files of <c>Objects/Goldens</c>.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class ObjectActionsTests
{
    private static readonly VectorInt2 s_sector = new(12, 4);

    [TestMethod]
    public void Placement()
    {
        var log = new ActionLog("Objects");

        foreach (TRVersion.Game game in new[] { TRVersion.Game.TRNG, TRVersion.Game.TombEngine })
        {
            foreach (EditorMode mode in new[] { EditorMode.Geometry, EditorMode.Lighting })
                log.Write($"light in {game}, mode {mode}", s => s.Workspace.Modes.SwitchMode(mode), static s => s.Workspace.Get<ObjectPlacement>().Place(new LightInstance(LightType.Point), s.Room1, s_sector), game);

            log.Write($"static mesh in {game}", static s => { }, static s => s.Workspace.Get<ObjectPlacement>().Place(new StaticInstance(), s.Room1, s_sector), game);
            log.Write($"static mesh that keeps its name and id in {game}", static s => { }, static s => s.Workspace.Get<ObjectPlacement>().Place(new StaticInstance { LuaName = "kept", ScriptId = 77 }, s.Room1, s_sector), game);
            log.Write($"memo in {game}", static s => { }, static s => s.Workspace.Get<ObjectPlacement>().Place(new MemoInstance(), s.Room1, s_sector), game);
            log.Write($"group with a light in {game}", static s => s.Workspace.Modes.SwitchMode(EditorMode.Lighting), static s => s.Workspace.Get<ObjectPlacement>().Place(NewGroup(), s.Room1, s_sector), game);
            log.Write($"names after the placement of a group in {game}", static s => { }, static s =>
            {
                ObjectGroup group = NewGroup();

                s.Workspace.Get<ObjectPlacement>().Place(group, s.Room1, s_sector);

                return string.Join(", ", group.Select(static member => member is PositionAndScriptBasedObjectInstance scripted ? $"'{scripted.LuaName}' {scripted.ScriptId}" : "none"));
            }, game);
            log.Write($"names of several objects at once in {game}", static s => { }, static s =>
            {
                // A group gives names to its members too, and an object that has a name keeps it.
                PositionAndScriptBasedObjectInstance[] objects = [new CameraInstance(), new CameraInstance(), new CameraInstance { LuaName = "kept", ScriptId = 77 }, new CameraInstance()];

                foreach (PositionAndScriptBasedObjectInstance instance in objects)
                    s.Room1.AddObject(s.Level, instance);

                NewObjectIds.Give(s.Workspace.Level, [objects[0], objects[1], objects[2], new ObjectGroup(objects[3])]);

                return string.Join(", ", objects.Select(static instance => $"'{instance.LuaName}' {instance.ScriptId}"));
            }, game);
        }

        log.Write("ghost block", static s => { }, static s => s.Workspace.Get<ObjectPlacement>().Place(new GhostBlockInstance(), s.Room1, s_sector));
        log.Write("second ghost block", static s => s.Room1.AddObject(s.Level, new GhostBlockInstance { SectorPosition = s_sector }), static s => s.Workspace.Get<ObjectPlacement>().Place(new GhostBlockInstance(), s.Room1, s_sector));
        log.Write("ghost block in a wall", static s => { }, static s => s.Workspace.Get<ObjectPlacement>().Place(new GhostBlockInstance(), s.Room1, new VectorInt2(4, 0)));
        log.Write("trigger, which has no place", static s => { }, static s => s.Workspace.Get<ObjectPlacement>().Place(new TriggerInstance(new RectangleInt2(1, 1, 1, 1)), s.Room1, s_sector));
        log.Write("moveable in a flip room", static s =>
        {
            Room flip = RoomCopy.Create(s.Room3, s.Level);

            s.Level.Rooms[4] = flip;
            (s.Room3.AlternateRoom, s.Room3.AlternateGroup, flip.AlternateBaseRoom, flip.AlternateGroup) = (flip, 0, s.Room3, 0);
        }, static s => s.Workspace.Get<ObjectPlacement>().Place(new MoveableInstance(), s.Level.Rooms[4], s_sector));
        log.Write("object on a slope, between two sectors", static s => s.Room1.Sectors[12, 4].SetHeight(SectorVerticalPart.QA, SectorEdge.XnZp, 1024),
            static s => s.Workspace.Get<ObjectPlacing>().Place(s.Room1, new Vector2(12.0f, 4.5f), new SinkInstance()));

        log.Write("ghost blocks over an area with one and with walls", static s => s.Room1.AddObject(s.Level, new GhostBlockInstance { SectorPosition = new VectorInt2(2, 1) }),
            static s => { CommandRefusedException.ReportOn(s.Workspace.Get<INotificationService>(), () => s.Workspace.Get<ObjectServices>().AddGhostBlocks(s.Room1, new SectorRegion(new RectangleInt2(1, 0, 2, 2)))); });
        log.Write("ghost blocks where all are", static s => s.Room1.AddObject(s.Level, new GhostBlockInstance { SectorPosition = new VectorInt2(2, 1) }),
            static s => { CommandRefusedException.ReportOn(s.Workspace.Get<INotificationService>(), () => s.Workspace.Get<ObjectServices>().AddGhostBlocks(s.Room1, new SectorRegion(new RectangleInt2(2, 1, 2, 1)))); });

        log.Write("Lara into a level with one", static s => s.Room3.AddObject(s.Level, new MoveableInstance { WadObjectId = WadMoveableId.Lara }), static s => s.Workspace.Get<ObjectPlacementCommands>().MoveLara(s.Room1, s_sector));
        log.Write("Lara into a level without one", static s => { }, static s => s.Workspace.Get<ObjectPlacementCommands>().MoveLara(s.Room1, s_sector));

        log.Write("box volume in a game without volumes", SelectArea, static s => s.Workspace.Get<ObjectPlacementCommands>().AddBoxVolumeInSelectedArea(static _ => { }));
        log.Write("box volume without sectors", static s => { }, static s => s.Workspace.Get<ObjectPlacementCommands>().AddBoxVolumeInSelectedArea(static _ => { }), TRVersion.Game.TombEngine);

        log.Verify();
    }

    [TestMethod]
    public void Deletion()
    {
        var log = new ActionLog("Objects");

        foreach (EditorMode mode in new[] { EditorMode.Geometry, EditorMode.Lighting })
        {
            log.Write($"light, mode {mode}", s =>
            {
                s.Workspace.Selection.SelectObject(s.Light);
                s.Workspace.Modes.SwitchMode(mode);
            }, static s => s.Workspace.Get<ObjectDeletion>().Delete([s.Light]));
            log.Write($"portal, mode {mode}", s =>
            {
                s.Workspace.Selection.SelectObject(s.Room1.Portals.First());
                s.Workspace.Modes.SwitchMode(mode);
            }, static s => s.Workspace.Get<ObjectDeletion>().Delete([s.Room1.Portals.First()]));
            log.Write($"portal between flipped rooms, mode {mode}", s =>
            {
                Flip(s, s.Room0, 4);
                Flip(s, s.Room1, 5);
                s.Workspace.Modes.SwitchMode(mode);
            }, static s => s.Workspace.Get<ObjectDeletion>().Delete([s.Room0.Portals.First()]));
        }

        log.Write("camera with its triggers", static s => { }, static s => s.Workspace.Get<ObjectDeletion>().Delete([s.Camera]));
        log.Write("camera and one of its triggers", static s => { }, static s => s.Workspace.Get<ObjectDeletion>().Delete([s.Camera, s.TriggerInRoom1]));
        log.Write("camera with its triggers, announced by the caller", static s => { }, static s => s.Workspace.Get<ObjectDeletion>().Delete([s.Camera], announceTriggers: false));
        log.Write("camera without an undo step", static s => { }, static s => s.Workspace.Get<ObjectDeletion>().Delete([s.Camera], recordUndo: false));
        log.Write("trigger", static s => s.Workspace.Selection.SelectObject(s.TriggerInRoom1), static s => s.Workspace.Get<ObjectDeletion>().Delete([s.TriggerInRoom1]));
        log.Write("selected group", static s => s.Workspace.Selection.SelectObject(new ObjectGroup([s.Camera, s.Light])), static s => s.Workspace.Get<ObjectDeletion>().Delete([s.Workspace.Selected<ObjectInstance>()]));
        log.Write("nothing", static s => { }, static s => s.Workspace.Get<ObjectDeletion>().Delete([]));

        log.Write("objects that no wad has", static s =>
        {
            s.Room1.AddObject(s.Level, new StaticInstance());
            s.Room1.AddObject(s.Level, new MoveableInstance());
            s.Room1.AddObject(s.Level, new ImportedGeometryInstance());
            s.Room1.AddObject(s.Level, new ImportedGeometryInstance { Model = new ImportedGeometry() });
        }, static s => string.Join(", ", MissingObjects.Of(s.Level, s.Room1).Select(static instance => $"{instance.GetType().Name} {instance.Room.Objects.ToList().IndexOf(instance)}")));

        log.Verify();
    }

    [TestMethod]
    public void MultiSelection()
    {
        var log = new ActionLog("Objects");

        log.Write("first object", static s => { }, static s => s.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(s.Camera));
        log.Write("first object while a trigger is selected", static s => s.Workspace.Selection.SelectObject(s.TriggerInRoom1), static s => s.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(s.Camera));
        log.Write("second object", static s => s.Workspace.Selection.SelectObject(s.Light), static s => s.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(s.Camera));
        log.Write("third object", static s => s.Workspace.Selection.SelectObject(new ObjectGroup([s.Camera, s.Light])), static s => s.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(s.FarCamera));
        log.Write("member of a group of two", static s => s.Workspace.Selection.SelectObject(new ObjectGroup([s.Camera, s.Light])), static s => s.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(s.Camera));
        log.Write("selected object again", static s => s.Workspace.Selection.SelectObject(s.Camera), static s => s.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(s.Camera));
        log.Write("trigger", static s => s.Workspace.Selection.SelectObject(s.Camera), static s => s.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(s.TriggerInRoom1));
        log.Write("group", static s => s.Workspace.Selection.SelectObject(s.Camera), static s => s.Workspace.Get<ObjectSelectionCommands>().ToggleSelection(new ObjectGroup([s.Camera, s.Light])));

        foreach (bool resetSelection in new[] { true, false })
        {
            log.Write($"objects of the selected sectors, which {(resetSelection ? "are not" : "stay")} selected", SelectArea, s => s.Workspace.Get<ObjectSelectionCommands>().SelectInArea(s.Workspace.Selection.Sectors, resetSelection));
            log.Write($"no object in the sectors, which {(resetSelection ? "are not" : "stay")} selected", static s => s.Workspace.Selection.SelectSectors(Sectors(14, 14, 15, 15)),
                s => s.Workspace.Get<ObjectSelectionCommands>().SelectInArea(s.Workspace.Selection.Sectors, resetSelection));
        }

        log.Write("objects beside the selected one", static s =>
        {
            SelectArea(s);
            s.Workspace.Selection.SelectObject(s.Light);
        }, static s => s.Workspace.Get<ObjectSelectionCommands>().SelectInArea(s.Workspace.Selection.Sectors));
        log.Write("no object beside the selected one", static s =>
        {
            s.Workspace.Selection.SelectSectors(Sectors(14, 14, 15, 15));
            s.Workspace.Selection.SelectObject(s.Light);
        }, static s => s.Workspace.Get<ObjectSelectionCommands>().SelectInArea(s.Workspace.Selection.Sectors));
        log.Write("objects of no sectors", static s => { }, static s => s.Workspace.Get<ObjectSelectionCommands>().SelectInArea(s.Workspace.Selection.Sectors));

        log.Verify();
    }

    [TestMethod]
    public void Searches()
    {
        var log = new ActionLog("Objects");
        IWadObject[] chosen = [new WadStatic(new WadStaticId(5))];

        static void AddMeshes(RoomStructureScenario s)
        {
            s.Room0.AddObject(s.Level, new StaticInstance { WadObjectId = new WadStaticId(5), RotationY = 1.0f });
            s.Room0.AddObject(s.Level, new MoveableInstance { WadObjectId = new WadMoveableId(5) });
            s.Room2.AddObject(s.Level, new StaticInstance { WadObjectId = new WadStaticId(5), RotationY = 2.0f });
        }

        log.Write("item, none chosen", AddMeshes, static s => s.Workspace.Get<ObjectSelectionCommands>().LocateItem());
        log.Write("item that is nowhere", s => s.Workspace.Picks.ChooseItems(chosen), static s => s.Workspace.Get<ObjectSelectionCommands>().LocateItem());
        log.Write("item three times", s =>
        {
            AddMeshes(s);
            s.Workspace.Picks.ChooseItems(chosen);
        }, static s =>
        {
            for (int search = 0; search < 3; search++)
                s.Workspace.Get<ObjectSelectionCommands>().LocateItem();
        });

        log.Write("no imported geometry", static s => { }, static s => s.Workspace.Get<ObjectSelectionCommands>().LocateImportedGeometry(null));
        log.Write("imported geometry that is nowhere", static s => s.Room0.AddObject(s.Level, new ImportedGeometryInstance { Model = new ImportedGeometry() }), static s => s.Workspace.Get<ObjectSelectionCommands>().LocateImportedGeometry(new ImportedGeometry()));
        log.Write("imported geometry", static s =>
        {
            s.Room0.AddObject(s.Level, new ImportedGeometryInstance { Model = new ImportedGeometry() });
            s.Room2.AddObject(s.Level, new ImportedGeometryInstance { Model = new ImportedGeometry() });
        }, static s => s.Workspace.Get<ObjectSelectionCommands>().LocateImportedGeometry(((ImportedGeometryInstance)s.Room2.Objects[^1]).Model));

        log.Write("floor below a camera", static s => { }, static s => s.Workspace.Get<ObjectSelectionCommands>().SelectFloorBelow(s.FarCamera));
        log.Write("floor below a camera outside of its room", static s => s.Camera.Position = new Vector3(-3000.0f, 0.0f, 0.0f), static s => s.Workspace.Get<ObjectSelectionCommands>().SelectFloorBelow(s.Camera));

        log.Write("statistics", static s =>
        {
            AddMeshes(s);
            s.Room3.AddObject(s.Level, new MoveableInstance { WadObjectId = new WadMoveableId(9) });
        }, static s =>
        {
            SlotCounts counts = SlotCounts.Of(s.Level);

            return $"moveables {string.Join(" ", counts.Moveables.Select(static pair => $"{pair.Key.TypeId}:{pair.Value}"))} of {counts.Moveables.Values.Sum()}, statics {string.Join(" ", counts.Statics.Select(static pair => $"{pair.Key.TypeId}:{pair.Value}"))} of {counts.Statics.Values.Sum()}";
        });

        log.Verify();
    }

    [TestMethod]
    public void MarksAndCopies() => StaUiThread.Run(() =>
    {
        var log = new ActionLog("Objects", nameof(MarksAndCopies));

        log.Write("bookmark", static s => { }, static s =>
        {
            s.Workspace.Get<ObjectSelectionCommands>().Bookmark(s.Camera);
            return s.Workspace.Picks.Bookmark;
        });
        log.Write("bookmark of nothing", static s => s.Workspace.Picks.SetBookmark(s.Camera), static s =>
        {
            s.Workspace.Get<ObjectSelectionCommands>().Bookmark(null);
            return s.Workspace.Picks.Bookmark;
        });

        log.Write("stamp of the selected object", static s => s.Workspace.Selection.SelectObject(s.Camera), static s =>
        {
            s.Workspace.Get<ObjectSelectionCommands>().Stamp(s.Camera);
            return DescribeStamp(s);
        });
        log.Write("stamp while nothing is selected", static s => { }, static s =>
        {
            s.Workspace.Get<ObjectSelectionCommands>().Stamp(s.Camera);
            return DescribeStamp(s);
        });
        log.Write("stamp of a trigger", static s => { }, static s => s.Workspace.Get<ObjectSelectionCommands>().Stamp(s.TriggerInRoom1));
        log.Write("stamp of nothing", static s => { }, static s => s.Workspace.Get<ObjectSelectionCommands>().Stamp(null));

        log.Write("split of a trigger along the selected sectors", SelectArea, static s => s.Workspace.Get<ObjectInteractiveCommands>().SplitOnSelection(s.TriggerInRoom1));
        log.Write("split of a trigger outside of the selected sectors", static s => s.Workspace.Selection.SelectSectors(Sectors(14, 14, 15, 15)), static s => s.Workspace.Get<ObjectInteractiveCommands>().SplitOnSelection(s.TriggerInRoom1));
        log.Write("split without sectors", static s => { }, static s => s.Workspace.Get<ObjectInteractiveCommands>().SplitOnSelection(s.TriggerInRoom1));
        log.Write("split of nothing", SelectArea, static s => s.Workspace.Get<ObjectInteractiveCommands>().SplitOnSelection(null));

        log.Write("item group in a game without them", static s => { }, static s => s.Workspace.Get<QuickItemGroupDialog>().Make(null), TRVersion.Game.TR4);
        log.Write("item group of the selected items", static s =>
        {
            foreach (uint id in new[] { 21u, 22u })
                s.Room1.AddObject(s.Level, new StaticInstance { ScriptId = id });

            s.Workspace.Selection.SelectObject(new ObjectGroup([s.Camera, .. s.Room1.Objects.OfType<StaticInstance>()]));
        }, static s =>
        {
            s.Workspace.Get<QuickItemGroupDialog>().Make(null);
            return System.Windows.Clipboard.GetText().ReplaceLineEndings("|");
        });

        log.Verify();
    });

    private static string DescribeStamp(RoomStructureScenario s)
    {
        var action = s.Workspace.StartedAction<EditorActionPlace>();
        ObjectInstance copy = action.CreateInstance(s.Level, s.Room1);

        return $"repeats {action.Repeat}, a copy {copy is CameraInstance && copy != s.Camera}, bookmark {s.Workspace.Picks.Bookmark == s.Camera}";
    }

    private static ObjectGroup NewGroup()
        => new([new StaticInstance { Position = new Vector3(1024.0f, 0.0f, 1024.0f) }, new CameraInstance { Position = new Vector3(2048.0f, 256.0f, 1024.0f) }, new LightInstance(LightType.Sun) { Position = new Vector3(0.0f, 0.0f, 512.0f) }]);

    private static void Flip(RoomStructureScenario s, Room room, int slot)
    {
        Room flip = RoomCopy.Create(room, s.Level);

        s.Level.Rooms[slot] = flip;
        (room.AlternateRoom, room.AlternateGroup, flip.AlternateBaseRoom, flip.AlternateGroup) = (flip, 0, room, 0);
        flip.Name = room.Name + " (Flipped)";
    }

    // The camera is on the sector (3, 3), the light on (5, 5), and the trigger of the room reaches from (8, 8) to (11, 10).
    private static void SelectArea(RoomStructureScenario s)
        => s.Workspace.Selection.SelectSectors(Sectors(3, 3, 9, 9));

    private static SectorSelection Sectors(int x0, int z0, int x1, int z1)
        => new() { Start = new VectorInt2(x0, z0), End = new VectorInt2(x1, z1) };
}
