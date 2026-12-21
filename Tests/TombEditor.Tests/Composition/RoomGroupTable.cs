using Nickelony.Toolkit.Commands;
using TombEditor.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The table that pins the cores of the Rooms group on purpose: every core is an Action (an agent may run it), except the two read-back queries, and each has a title and a description in the English file.
/// </summary>
internal static class RoomGroupTable
{
    /// <summary>Gets the rows of the table.</summary>
    public static IReadOnlyList<GroupCommandRow> Rows { get; } =
    [
        new(RoomCommandIds.List, CommandKind.Query, "Rooms.List"),
        new(RoomCommandIds.Get, CommandKind.Query, "Rooms.Get"),
        new(RoomCommandIds.Add, CommandKind.Action, "Rooms.Add"),
        new(RoomCommandIds.Delete, CommandKind.Action, "Rooms.Delete"),
        new(RoomCommandIds.Duplicate, CommandKind.Action, "Rooms.Duplicate"),
        new(RoomCommandIds.Move, CommandKind.Action, "Rooms.Move"),
        new(RoomCommandIds.Transform, CommandKind.Action, "Rooms.Transform"),
        new(RoomCommandIds.Merge, CommandKind.Action, "Rooms.Merge"),
        new(RoomCommandIds.Split, CommandKind.Action, "Rooms.Split"),
        new(RoomCommandIds.Crop, CommandKind.Action, "Rooms.Crop"),
        new(RoomCommandIds.CreateAdjoining, CommandKind.Action, "Rooms.CreateAdjoining"),
        new(RoomCommandIds.SetFlag, CommandKind.Action, "Rooms.SetFlag"),
        new(RoomCommandIds.Rename, CommandKind.Action, "Rooms.Rename"),
        new(RoomCommandIds.Edit, CommandKind.Action, "Rooms.Edit"),
        new(RoomCommandIds.SelectConnected, CommandKind.Action, "Rooms.SelectConnected"),
        new(RoomCommandIds.SelectWhere, CommandKind.Action, "Rooms.SelectWhere"),
        new(RoomCommandIds.SelectByTags, CommandKind.Action, "Rooms.SelectByTags"),
        new(RoomCommandIds.SelectPrevious, CommandKind.Action, "Rooms.SelectPrevious"),
        new(RoomCommandIds.SwitchFlip, CommandKind.Action, "Rooms.SwitchFlip")
    ];

    /// <summary>Gets the legacy commands of the type Rooms that the group leaves with the legacy contributor, each with the reason.</summary>
    public static IReadOnlyDictionary<string, string> LeftLegacy { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["ExportRooms"] = "a file dialog, a settings dialog and a thread that writes the file",
        ["ImportRooms"] = "a file dialog and a long import that reads the file",
        ["EditAmbientLight"] = "a color picker that edits live",
        ["ApplyRoomProperties"] = "a tool window",
        ["ToggleClassicPortalMirror"] = "works on the selected portal, an object that the Objects group addresses"
    };
}
