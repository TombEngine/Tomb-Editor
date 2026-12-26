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
        new(RoomCommandIds.Resize, CommandKind.Action, "Rooms.Resize"),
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

    /// <summary>Gets the interactive commands of the type Rooms that another group claims, each with the contributor of that group and the reason.</summary>
    public static IReadOnlyDictionary<string, (string Contributor, string Reason)> OfOtherGroups { get; } = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
    {
        ["EditAmbientLight"] = ("lights", "the ambient light is lighting"),
        ["ToggleClassicPortalMirror"] = ("sectors", "it works on the selected portal")
    };
}
