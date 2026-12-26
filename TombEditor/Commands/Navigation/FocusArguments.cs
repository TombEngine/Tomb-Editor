#nullable enable

using System.ComponentModel;
using TombEditor.Commands.Objects;

namespace TombEditor.Commands.Navigation;

/// <summary>The arguments of <c>view.focus</c>: a room with an optional area of its sectors, or an object.</summary>
/// <param name="Room">The slot of the room to show.</param>
/// <param name="Area">The sectors of the room to select and show.</param>
/// <param name="Object">The object to select and show, instead of a room.</param>
public sealed record FocusArguments(
    [property: Description("The slot of the room to select and show. Give it alone, or with area. Leave it out when you give object.")] int? Room = null,
    [property: Description("The sectors of the room to select and show, in the coordinates of the room. Needs room.")] SectorRect? Area = null,
    [property: Description("The object to select and show: its room, index and fingerprint from objects.list or another list, or its script id, or its Lua name. Give it instead of room.")] ObjectTarget? Object = null);

/// <summary>A point in world units.</summary>
/// <param name="X">The x coordinate.</param>
/// <param name="Y">The height.</param>
/// <param name="Z">The z coordinate.</param>
public sealed record WorldPoint(
    [property: Description("The x coordinate, in world units of the level (1024 units are a sector).")] float X,
    [property: Description("The height, in world units of the level (256 units are a click); up is positive.")] float Y,
    [property: Description("The z coordinate, in world units of the level.")] float Z);

/// <summary>The answer of <c>view.focus</c>.</summary>
/// <param name="Room">The slot of the room that is selected now.</param>
/// <param name="RoomName">The name of that room.</param>
/// <param name="Area">The sectors that are selected now, or <see langword="null"/> when the focus is not on an area.</param>
/// <param name="Object">The object that is selected now, or <see langword="null"/> when the focus is not on an object.</param>
/// <param name="CameraTarget">The point that the camera of the 3D view looks at now.</param>
/// <param name="CameraDistance">The distance of the camera from that point.</param>
/// <param name="ShownIn3D">Whether the 3D view is showing; it is not while the editor shows the 2D map.</param>
public sealed record FocusResult(
    [property: Description("The slot of the room that is selected now.")] int Room,
    [property: Description("The name of that room.")] string RoomName,
    [property: Description("The sectors that are selected now, or null when the focus is not on an area.")] SectorRect? Area,
    [property: Description("The object that is selected now, with its address, or null when the focus is not on an object.")] ObjectSummary? Object,
    [property: Description("The point that the camera of the 3D view looks at now, in world units of the level.")] WorldPoint CameraTarget,
    [property: Description("The distance of the camera from that point, in world units. The camera keeps its angles.")] float CameraDistance,
    [property: Description("Whether the 3D view is showing. It is false while the user has the 2D map open: the selection still follows, the camera shows it when the user returns to 3D.")] bool ShownIn3D);
