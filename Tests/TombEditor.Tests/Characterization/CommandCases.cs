using TestSupport;
using TombEditor.Commands;
using TombEditor.Objects;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.Characterization;

/// <summary>One run of one command on a fresh fixture.</summary>
/// <param name="Command">The name of the command.</param>
/// <param name="Name">The name of the case; empty for the primary case of the command.</param>
/// <param name="Selection">What is selected when the command runs.</param>
/// <param name="Prelude">The commands that run before the measurement starts, in order (to give Undo and Redo something to do).</param>
/// <param name="Action">What runs instead of the command, for a case that the command cannot reach (for example the delete of several objects of the object list), or <see langword="null"/> to run the command.</param>
/// <param name="Setup">What changes the fixture before the measurement starts, for a case that needs more than the fixture holds (for example a trigger that points at an object through its timer), or <see langword="null"/> for none.</param>
public sealed record CommandCase(string Command, string Name, Selection Selection, string[]? Prelude = null, Action<Workspace, FixtureHandles>? Action = null, Action<Workspace, FixtureHandles>? Setup = null)
{
    /// <summary>Gets the name of the golden file of the case.</summary>
    public string GoldenName
        => Command + (Name.Length == 0 ? string.Empty : "." + Name);

    /// <inheritdoc/>
    public override string ToString()
        => GoldenName;
}

/// <summary>The cases of the commands: one primary case with the selection that suits the type of the command, and a few more where another selection takes another path.</summary>
public static class CommandCases
{
    private static readonly Selection s_ceilingSlope = Selection.Area("ceiling-slope", new RectangleInt2(6, 6, 7, 7));

    private static readonly Selection s_freeCeiling = Selection.Area("ceiling-free", new RectangleInt2(6, 4, 6, 5));

    private static readonly Dictionary<string, CommandCase[]> s_additional = Additional();

    private static readonly Dictionary<string, Selection> s_primary = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SplitSectorObjectOnSelection"] = Selection.ObjectAndSectors("SwitchTrigger", new RectangleInt2(6, 2, 6, 2)),
        ["RotateRoomsClockwise"] = Selection.InMapAll,
        ["RotateRoomsCounterClockwise"] = Selection.InMapAll,
        ["MirrorRoomsX"] = Selection.InMapAll,
        ["MirrorRoomsZ"] = Selection.InMapAll,
        ["MoveRoomLeft"] = Selection.OnIsland,
        ["MoveRoomRight"] = Selection.OnIsland,
        ["MoveRoomForward"] = Selection.OnIsland,
        ["MoveRoomBack"] = Selection.OnIsland,
        ["MoveRoomUp"] = Selection.OnIsland,
        ["MoveRoomDown"] = Selection.OnIsland,
        ["MoveRoomUp4Clicks"] = Selection.OnIsland,
        ["MoveRoomDown4Clicks"] = Selection.OnIsland,
        ["NewRoomUp"] = Selection.InSectors,
        ["NewRoomDown"] = Selection.InSectors,
        ["NewRoomLeft"] = Selection.Area("west-edge", new RectangleInt2(0, 6, 0, 7)),
        ["NewRoomRight"] = Selection.Area("east-edge", new RectangleInt2(9, 6, 9, 7)),
        ["NewRoomFront"] = Selection.Area("north-edge", new RectangleInt2(6, 9, 7, 9)),
        ["NewRoomBack"] = Selection.Area("south-edge", new RectangleInt2(6, 0, 7, 0)),
        ["SplitRoom"] = Selection.InSectors,
        ["AddGhostBlocksToSelection"] = Selection.InSectors,
        ["MoveLara"] = Selection.InSectors,
        ["AddItem"] = Selection.WithItem,
        ["LocateItem"] = Selection.WithItem,
        ["AddPortal"] = s_freeCeiling,
        ["SwitchGeometryMode"] = Selection.InMap,
        ["SelectPreviousRoom"] = Selection.InRoom with { Key = "room-after-visiting-annex", VisitedRoom = FixtureLevel.AnnexSlot },
        ["ToggleOpacity2"] = Selection.Object("WallPortal"),
        ["SetBlendModeNormal"] = Selection.InSectors.WithBlendMode(BlendMode.Additive),
        ["ToggleNoOpacity"] = Selection.Object("CeilingPortal"),
        ["ToggleOpacity"] = Selection.Object("CeilingPortal"),
        ["ToggleClassicPortalMirror"] = Selection.Object("CeilingPortal"),
        ["AddFlybyCamera"] = Selection.Object("FlybyFirst"),
        ["PreviewCamera"] = Selection.Object("FlybyFirst"),
        ["SelectAllObjectsInArea"] = Selection.InSectors,
        ["MoveObjectToCurrentRoom"] = new Selection("object-AnnexMoveable-in-hall", EditorMode.Geometry, [FixtureLevel.HallSlot], null, "AnnexMoveable")
    };

    /// <summary>Gets the selection that suits the type of a command.</summary>
    /// <param name="type">The type of the command.</param>
    public static Selection DefaultSelection(CommandType type)
        => type switch
        {
            CommandType.Geometry or CommandType.Sectors or CommandType.Textures or CommandType.Lighting => Selection.InSectors,
            CommandType.Rooms => Selection.InMap,
            CommandType.Objects or CommandType.Edit => Selection.Object("Door"),
            _ => Selection.InRoom
        };

    /// <summary>Gets the cases of all commands that are not skipped, in the order of the command names.</summary>
    public static IReadOnlyList<CommandCase> All { get; } = Create();

    /// <summary>Gets the names of the commands that the override tables name; each must be a command that is not skipped.</summary>
    public static IEnumerable<string> OverrideKeys
        => s_primary.Keys.Concat(s_additional.Keys);

    /// <summary>Gets a case by the name of its command and its own name.</summary>
    /// <param name="command">The name of the command.</param>
    /// <param name="name">The name of the case, or an empty string for the primary case.</param>
    public static CommandCase Find(string command, string name = "")
        => All.SingleOrDefault(item => item.Command == command && item.Name == name)
            ?? throw new InvalidOperationException($"There is no case {command} {name}.");

    private static Dictionary<string, CommandCase[]> Additional()
    {
        var table = new Dictionary<string, CommandCase[]>(StringComparer.OrdinalIgnoreCase);

        void Add(string command, string name, Selection selection, string[]? prelude = null, Action<Workspace, FixtureHandles>? action = null, Action<Workspace, FixtureHandles>? setup = null)
        {
            CommandCase item = new(command, name, selection, prelude, action, setup);

            table[command] = table.TryGetValue(command, out CommandCase[]? existing) ? [.. existing, item] : [item];
        }

        Add("Delete", "trigger", Selection.Object("SwitchTrigger"));

        // The object list deletes a selection of an object and a trigger that points at it; the command deletes one selected object only.
        Add("Delete", "object-and-trigger", Selection.Object("Door"), action: (workspace, handles) => workspace.Get<ObjectDeletion>().Delete([handles.Get("Door"), handles.Get("SwitchTrigger")]));

        // A portal exists on both sides of a wall, so its delete is a room structure step; with an object it is still one step.
        Add("Delete", "portal", Selection.Object("WallPortal"));
        Add("Delete", "portal-and-object", Selection.Object("WallPortal"), action: (workspace, handles) => workspace.Get<ObjectDeletion>().Delete([handles.Get("WallPortal"), handles.Get("Door")]));

        // A flip effect keeps the static mesh or the room that it works on in its timer, and an action trigger keeps one in its extra. The trigger is in the
        // island, which no portal connects to the room of the object, so only the parameter ties it to the object.
        Add("Delete", "object-in-timer", Selection.Object("Statue"),
            setup: (workspace, handles) => AddTriggerInIsland(workspace, handles, TriggerTargetType.FlipEffect, 160, timer: handles.Statue));
        Add("Delete", "object-in-extra", Selection.Object("Statue"),
            setup: (workspace, handles) => AddTriggerInIsland(workspace, handles, TriggerTargetType.ActionNg, 3, timer: new TriggerParameterUshort(1), extra: handles.Statue));
        Add("DeleteRooms", "room-in-timer", Selection.InRoom,
            setup: (workspace, handles) => AddTriggerInIsland(workspace, handles, TriggerTargetType.FlipEffect, 176, timer: handles.Hall));

        // Rotating or mirroring replaces the rooms with new instances; a trigger of a room that stays (the island) has to follow to the new instance.
        Add("RotateRoomsClockwise", "room-in-timer", Selection.InMapAll,
            setup: (workspace, handles) => AddTriggerInIsland(workspace, handles, TriggerTargetType.FlipEffect, 176, timer: handles.Hall));
        Add("MirrorRoomsX", "room-in-timer", Selection.InMapAll,
            setup: (workspace, handles) => AddTriggerInIsland(workspace, handles, TriggerTargetType.FlipEffect, 176, timer: handles.Hall));

        Add("Delete", "rooms", Selection.InMap);
        Add("Delete", "sectors", Selection.InSectors);

        // In the 2D map, an object of the selected room that the object list shows as selected is deleted, not the room.
        Add("Delete", "map-object", new Selection("map-object-Light", EditorMode.Map2D, [FixtureLevel.HallSlot], null, "Light"));
        Add("SelectAll", "rooms", Selection.InMap);
        Add("DeleteRooms", "room", Selection.InRoom);
        Add("CancelAnyAction", "object", Selection.Object("Door"));
        Add("CancelAnyAction", "sectors", Selection.InSectors);
        Add("SelectFloorBelowObject", "nothing", Selection.InRoom);
        Add("RotateObjectLeft", "light", Selection.Object("Light"));
        Add("RotateObjectLeft", "volume", Selection.Object("BoxVolume"));
        Add("MoveObjectUp", "ghost", Selection.Object("Ghost"));
        Add("RaiseQA1Click", "object", Selection.Object("Door"));
        Add("RaiseQA1Click", "ghost", Selection.Object("Ghost"));
        Add("LowerQA1Click", "ghost", Selection.Object("Ghost"));
        Add("SplitSectorObjectOnSelection", "ghost", Selection.ObjectAndSectors("Ghost", new RectangleInt2(4, 3, 4, 3)));
        Add("SplitSectorObjectOnSelection", "camera-trigger", Selection.ObjectAndSectors("CameraTrigger", new RectangleInt2(6, 3, 6, 3)));
        Add("AddPortal", "no-candidates", Selection.InSectors);

        foreach (string command in new[] { "AverageCeiling", "ConvertCeilingToQuads", "SmoothCeiling", "RealignCeilingToStepHeight", "FlipCeilingSplit" })
            Add(command, "ceiling-slope", s_ceilingSlope);

        // Undo and Redo need something to undo and redo.
        Add("Undo", "after-edit", Selection.InSectors, ["RaiseQA1Click"]);
        Add("Redo", "after-undo", Selection.InSectors, ["RaiseQA1Click", "Undo"]);

        // The commands that depend on the game version, in a legacy (TR2) level.
        foreach (string command in new[] { "AddSprite", "AddBoxVolume", "AddSphereVolume", "SetMonkeyswing", "SetClimbPositiveZ", "SetBeetleCheckpoint", "SetRoomNoLensflare",
            "SetRoomNoCaustics", "SetRoomCold", "SetRoomDamage", "GenerateObjectNames", "MakeQuickItemGroup" })
        {
            Add(command, "tr2", Selection.Legacy);
        }

        // Refusals of the Rooms wrappers: the toast of the command, which is the refusal of a core that the wrapper shows.
        // The hall is connected to the annex, so it may not move sideways.
        Add("MoveRoomLeft", "connected", Selection.InRoom);

        // A room at a side must touch the border of the room.
        Add("NewRoomLeft", "inside", Selection.InSectors);

        // The area around a corner is too small to split.
        Add("SplitRoom", "corner", Selection.Area("corner", new RectangleInt2(0, 0, 0, 0)));

        // A level with no free slot refuses the commands that make a room, with the toast of the command that adds one.
        Add("AddNewRoom", "full", Selection.InRoom, setup: static (workspace, _) => RoomSlots.Fill(workspace));
        Add("DuplicateRoom", "full", Selection.InRoom, setup: static (workspace, _) => RoomSlots.Fill(workspace));
        Add("SplitRoom", "full", Selection.InSectors, setup: static (workspace, _) => RoomSlots.Fill(workspace));
        Add("NewRoomUp", "full", Selection.InSectors, setup: static (workspace, _) => RoomSlots.Fill(workspace));

        // The refusals of the Objects commands: a toast with the text and the kind of the command, or no reaction, and no change of the level that is not in the golden.
        Add("AddItem", "no-item", Selection.InRoom);
        Add("AddItem", "flipped-room", new Selection("flipped-room-item", EditorMode.Geometry, [FixtureLevel.FlippedSlot], null, null, ChosenItem: true));
        Add("MoveObjectToCurrentRoom", "same-room", Selection.Object("Door"));
        Add("AddGhostBlocksToSelection", "no-free-sector", Selection.Area("ghost-sector", new RectangleInt2(4, 3, 4, 3)));
        Add("RotateObjectUp", "static", Selection.Object("Statue"));
        Add("MoveObjectUp", "portal", Selection.Object("WallPortal"));

        return table;
    }

    private static void AddTriggerInIsland(Workspace workspace, FixtureHandles handles, TriggerTargetType targetType, ushort target, ITriggerParameter timer, ITriggerParameter? extra = null)
    {
        handles.Island.AddObject(workspace.Level, new TriggerInstance(new RectangleInt2(2, 2, 2, 2))
        {
            TriggerType = TriggerType.Trigger,
            TargetType = targetType,
            Target = new TriggerParameterUshort(target),
            Timer = timer,
            Extra = extra
        });
    }

    private static List<CommandCase> Create()
    {
        var cases = new List<CommandCase>();

        foreach (CommandObj command in CommandHandler.Commands.OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            if (SkippedCommands.All.ContainsKey(command.Name))
                continue;

            Selection primary = s_primary.TryGetValue(command.Name, out Selection? chosen) ? chosen : DefaultSelection(command.Type);

            cases.Add(new CommandCase(command.Name, string.Empty, primary));

            if (s_additional.TryGetValue(command.Name, out CommandCase[]? more))
                cases.AddRange(more);
        }

        return cases;
    }
}
