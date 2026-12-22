#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;

namespace TombEditor.Commands.Navigation;

/// <summary>The answer of <c>view.selection</c>: what the user has selected now, in the shape of the answer of <c>view.focus</c>.</summary>
/// <param name="Room">The slot of the selected room.</param>
/// <param name="RoomName">The name of that room.</param>
/// <param name="Rooms">The slots of all the selected rooms.</param>
/// <param name="Area">The bounds of the selected sectors, or <see langword="null"/> when none are selected.</param>
/// <param name="Cells">The rectangles of the selected sectors, or <see langword="null"/> when they are the whole area.</param>
/// <param name="MoreCells">The number of rectangles after those listed.</param>
/// <param name="HalvesSelected">Whether only one diagonal half of some selected sectors is selected.</param>
/// <param name="Object">The selected object, or <see langword="null"/>.</param>
/// <param name="ObjectFingerprint">The fingerprint of the object list of the room of the selected object, or <see langword="null"/>.</param>
/// <param name="Group">The selected objects when the user selected several, or <see langword="null"/>.</param>
/// <param name="MoreGrouped">The number of selected objects after those listed.</param>
/// <param name="ShownIn3D">Whether the 3D view is showing.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record SelectionResult(
    [property: Description("The slot of the selected room: the room that the commands of the menus act on and that the 3D view shows, the first of the selected rooms. Null only for a level without rooms.")] int? Room,
    [property: Description("The name of that room, or null.")] string? RoomName,
    [property: Description("The slots of all the selected rooms, the selected room first. More than one when the user selected several rooms, in the 2D map or with Ctrl.")] IReadOnlyList<int> Rooms,
    [property: Description("The bounds of the sectors that the user selected in the selected room, in the coordinates of that room, as the area argument of the sector commands takes them; null when no sectors are selected.")] SectorRect? Area,
    [property: Description("The rectangles of the selected sectors when they are not every sector of the area, as the cells argument of the sector commands takes them (at most 256); null when every sector of the area is selected.")] IReadOnlyList<SectorRect>? Cells,
    [property: Description("The number of rectangles of the selected sectors after the 256 listed in cells; they are not listed. A sector command takes at most 256 cells, and its area must be the bounds of its cells, so change such a selection in parts, each part with the bounds of its own cells as its area.")] int MoreCells,
    [property: Description("Whether the user selected only one diagonal half of some of the selected sectors. The area and the cells name their whole sectors.")] bool HalvesSelected,
    [property: Description("The selected object, with its address (its room and its index in objects.list of that room), or null when no single object is selected.")] ObjectSummary? Object,
    [property: Description("The fingerprint of the object list of the room of the selected object, as objects.list gives it: with the room and the index of the object it addresses the object in the objects commands. Null when no single object is selected.")] string? ObjectFingerprint,
    [property: Description("The selected objects (at most 200), by room and index, when the user selected several, with Ctrl or in the object list; null when no more than one is selected. Address one with objects.list of its room.")] IReadOnlyList<ObjectSummary>? Group,
    [property: Description("The number of selected objects after the 200 listed.")] int MoreGrouped,
    [property: Description("Whether the 3D view is showing. It is false while the user has the 2D map open, where the selected rooms are what the user works on.")] bool ShownIn3D,
    [property: Description("The fingerprint of the values of this answer; it changes when the selection of the user changes.")] string Fingerprint);
