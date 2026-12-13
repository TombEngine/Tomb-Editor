using TombLib;

namespace TombEditor.Tests.Characterization;

/// <summary>One run of one command on a fresh fixture.</summary>
/// <param name="Command">The name of the command.</param>
/// <param name="Name">The name of the case; empty for the primary case of the command.</param>
/// <param name="Selection">What is selected when the command runs.</param>
public sealed record CommandCase(string Command, string Name, Selection Selection)
{
    /// <summary>Gets the path of the golden of the case, below the folder of the command goldens.</summary>
    public string GoldenFileName
        => Command + (Name.Length == 0 ? string.Empty : "." + Name) + ".txt";

    /// <inheritdoc/>
    public override string ToString()
        => Command + (Name.Length == 0 ? string.Empty : "." + Name);
}

/// <summary>The cases of the commands: one primary case with the selection that suits the type of the command, and a few more where another selection takes another path.</summary>
public static class CommandCases
{
    private static readonly Selection CeilingSlope = Selection.Area("ceiling-slope", new RectangleInt2(6, 6, 7, 7));

    private static readonly Dictionary<string, (string Name, Selection Selection)[]> s_additional = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Delete"] = [("trigger", Selection.Object("SwitchTrigger")), ("rooms", Selection.InMap), ("sectors", Selection.InSectors)],
        ["SelectAll"] = [("rooms", Selection.InMap)],
        ["DeleteRooms"] = [("room", Selection.InRoom)],
        ["CancelAnyAction"] = [("object", Selection.Object("Door")), ("sectors", Selection.InSectors)],
        ["SelectFloorBelowObject"] = [("nothing", Selection.InRoom)],
        ["RotateObjectLeft"] = [("light", Selection.Object("Light")), ("volume", Selection.Object("BoxVolume"))],
        ["MoveObjectUp"] = [("ghost", Selection.Object("Ghost"))],
        ["RaiseQA1Click"] = [("object", Selection.Object("Door")), ("ghost", Selection.Object("Ghost"))],
        ["LowerQA1Click"] = [("ghost", Selection.Object("Ghost"))],
        ["SplitSectorObjectOnSelection"] = [("ghost", Selection.ObjectAndSectors("Ghost", new RectangleInt2(4, 3, 4, 3))), ("camera-trigger", Selection.ObjectAndSectors("CameraTrigger", new RectangleInt2(6, 3, 6, 3)))],
        ["AddPortal"] = [("free-ceiling", Selection.Area("ceiling-free", new RectangleInt2(6, 4, 6, 5)))],
        ["AverageCeiling"] = [("ceiling-slope", CeilingSlope)],
        ["ConvertCeilingToQuads"] = [("ceiling-slope", CeilingSlope)],
        ["SmoothCeiling"] = [("ceiling-slope", CeilingSlope)],
        ["RealignCeilingToStepHeight"] = [("ceiling-slope", CeilingSlope)],
        ["FlipCeilingSplit"] = [("ceiling-slope", CeilingSlope)]
    };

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
        ["ToggleNoOpacity"] = Selection.Object("CeilingPortal"),
        ["ToggleOpacity"] = Selection.Object("CeilingPortal"),
        ["ToggleOpacity2"] = Selection.Object("CeilingPortal"),
        ["ToggleClassicPortalMirror"] = Selection.Object("CeilingPortal"),
        ["AddFlybyCamera"] = Selection.Object("FlybyFirst"),
        ["PreviewCamera"] = Selection.Object("FlybyFirst"),
        ["SelectAllObjectsInArea"] = Selection.InSectors,
        ["MoveObjectToCurrentRoom"] = new Selection("object-AnnexMoveable-in-hall", EditorMode.Geometry, [FixtureLevel.HallSlot], null, "AnnexMoveable"),
        ["SelectBookmarkedObject"] = Selection.Object("Door"),
        ["EditObjectColor"] = Selection.Object("Statue")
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

    /// <summary>Gets the cases of all commands that are not skipped, in the order of the command list.</summary>
    public static IReadOnlyList<CommandCase> All { get; } = Create();

    private static List<CommandCase> Create()
    {
        var cases = new List<CommandCase>();

        foreach (CommandObj command in CommandHandler.Commands.OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            if (SkippedCommands.All.ContainsKey(command.Name))
                continue;

            Selection primary = s_primary.TryGetValue(command.Name, out Selection? chosen) ? chosen : DefaultSelection(command.Type);

            cases.Add(new CommandCase(command.Name, string.Empty, primary));

            if (s_additional.TryGetValue(command.Name, out (string Name, Selection Selection)[]? more))
            {
                foreach ((string name, Selection selection) in more)
                    cases.Add(new CommandCase(command.Name, name, selection));
            }
        }

        return cases;
    }
}
