#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombEditor.Rendering;

namespace TombEditor.Commands.Navigation;

/// <summary>The arguments of <c>view.look</c>: what the camera of the look shows, the size of the picture and what is drawn.</summary>
/// <param name="Room">The slot of the room to frame.</param>
/// <param name="Area">The sectors of the room to frame.</param>
/// <param name="Object">The object to frame.</param>
/// <param name="Position">The position of the camera.</param>
/// <param name="Target">The point that the camera looks at.</param>
/// <param name="Heading">The direction that the camera looks toward, in degrees.</param>
/// <param name="Pitch">How far the camera looks down, in degrees.</param>
/// <param name="Distance">The distance of the camera from what it looks at, in world units.</param>
/// <param name="FieldOfView">The vertical field of view, in degrees.</param>
/// <param name="Width">The width of the picture, in pixels.</param>
/// <param name="Height">The height of the picture, in pixels.</param>
/// <param name="Shading">How the faces of the rooms are shaded.</param>
/// <param name="Rooms">Which rooms are drawn.</param>
/// <param name="Moveables">Whether moveables are drawn.</param>
/// <param name="Statics">Whether static meshes are drawn.</param>
/// <param name="ImportedGeometry">Whether imported geometry is drawn.</param>
/// <param name="Markers">Whether the markers of lights, cameras and the other objects without a mesh are drawn.</param>
/// <param name="GhostBlocks">Whether ghost blocks are drawn.</param>
/// <param name="Volumes">Whether volumes are drawn.</param>
/// <param name="Horizon">Whether the horizon is drawn.</param>
/// <param name="RoomLabels">Whether the rooms are labeled with their slot and name.</param>
/// <param name="MarkTarget">Whether the framed area or object is marked.</param>
/// <param name="Lara">Where Lara stands in the picture to show the scale, or <see langword="null"/> for a picture without her.</param>
public sealed record LookArguments(
    [property: Description("The slot of the room to frame, as view.focus frames it: the whole room, or with area some of its sectors. Give room, object, or target (with an optional position), one of them.")] int? Room = null,
    [property: Description("The sectors of the room to frame, in the coordinates of the room. Needs room.")] SectorRect? Area = null,
    [property: Description("The object to frame, as view.focus frames it: its room, index and fingerprint from objects.list or another list, or its script id, or its Lua name. Give it instead of room or target.")] ObjectTarget? Object = null,
    [property: Description("Where the camera stands, in world units; give it with target, and leave heading, pitch and distance out, which follow from the two points.")] WorldPoint? Position = null,
    [property: Description("The point that the camera looks at, in world units. With position the camera stands there; without it the camera turns around the target by heading, pitch and distance.")] WorldPoint? Target = null,
    [property: Description("The direction that the camera looks toward, in degrees: 0 looks toward +Z (north with the default directions of the editor), 90 toward +X (east), 180 toward -Z, 270 toward -X. 0 by default, as the reset of the camera of the editor.")] float? Heading = null,
    [property: Description("How far the camera looks down, in degrees from -90 to 90: 90 looks straight down on a floor plan, 0 is level, -90 looks straight up. About 34 by default, as the reset of the camera of the editor.")] float? Pitch = null,
    [property: Description("The distance of the camera from the room, area, object or target, in world units (1024 are a sector), from 1 to 1000000. By default the distance of view.focus: a room or an area is shown whole (from farther the larger it is), an object or a target from 3 sectors.")] float? Distance = null,
    [property: Description("The vertical field of view, in degrees from 10 to 120; 50 by default, as the 3D view of the editor.")] float FieldOfView = 50.0f,
    [property: Description("The width of the picture in pixels, from 64 to 1024; 768 by default.")] int Width = 768,
    [property: Description("The height of the picture in pixels, from 64 to 1024; 512 by default.")] int Height = 512,
    [property: Description("How the faces of the rooms are shaded: textured (the textures at full brightness, as the Face edit mode; the default), lit (the textures and objects in the lighting of their rooms, as the Lighting mode), or geometry (the colors of the sector kinds with a grid, as the Geometry mode: floors, walls, triggers, portals and the other kinds in the colors of the editor).")] LookShading Shading = LookShading.Textured,
    [property: Description("Which rooms are drawn: room (only the room the look starts from), portals (that room and the rooms its portals lead to, as the 3D view draws them; the default) or all (every room of the level). The look starts from the framed room, or from the room whose open space holds the camera (else the target), as space.at finds it, flip rooms left out; when the open space of no room holds either (both in walls, under floors, over ceilings or outside the rooms), every room is drawn. Only the rooms inside the view are drawn.")] LookRoomScope Rooms = LookRoomScope.Portals,
    [property: Description("Whether moveables are drawn: Lara, enemies, pickups, doors, switches and the other animated objects. On by default.")] bool Moveables = true,
    [property: Description("Whether static meshes are drawn. On by default.")] bool Statics = true,
    [property: Description("Whether imported geometry is drawn. On by default.")] bool ImportedGeometry = true,
    [property: Description("Whether the markers of the objects that have no mesh in the game are drawn: lights, cameras, flyby cameras, sinks, sound sources, memos and the like, the room sprites, and the outlines of invisible faces. On by default.")] bool Markers = true,
    [property: Description("Whether ghost blocks are drawn. Off by default.")] bool GhostBlocks = false,
    [property: Description("Whether volumes are drawn: their markers, and their shapes in Tomb Engine levels. Off by default.")] bool Volumes = false,
    [property: Description("Whether the horizon (the sky of the level) is drawn behind the rooms, when the wads of the level have one: the background is black behind it. On by default; off, or without a horizon, the background is the gray of the 3D view (darker behind flip rooms).")] bool Horizon = true,
    [property: Description("Whether every drawn room is labeled with its slot and name at its middle. Off by default.")] bool RoomLabels = false,
    [property: Description("Whether the framed area is outlined and the framed object tinted, as the editor shows a selection, so you can find it in the picture. On by default; it marks nothing for a camera given by target.")] bool MarkTarget = true,
    [property: Description("Stands Lara in the picture, and only there, to show how large things are: {} beside what the look frames, x and z for a sector of the room, or position for an exact place.")] LookLaraPlace? Lara = null);

/// <summary>Where Lara stands in the picture of a look.</summary>
/// <param name="X">The sector on X.</param>
/// <param name="Z">The sector on Z.</param>
/// <param name="Position">The point under her feet, in world units, instead of a sector.</param>
/// <param name="Heading">The direction that she looks toward, or <see langword="null"/> for the camera.</param>
public sealed record LookLaraPlace(
    [property: Description("The sector on X, in the coordinates of the room that the look starts from. Give it with z, or neither to stand her beside what is framed.")] int? X = null,
    [property: Description("The sector on Z.")] int? Z = null,
    [property: Description("The point under her feet in world units, in any room and at any height, instead of x and z.")] WorldPoint? Position = null,
    [property: Description("The direction that she looks toward, in degrees counted as the heading of the camera: 0 toward +Z, 90 toward +X. Without it she looks at the camera.")] float? Heading = null);

/// <summary>What <c>view.look</c> answers, besides the picture.</summary>
/// <param name="Room">The slot of the room that the look started from.</param>
/// <param name="RoomName">The name of that room.</param>
/// <param name="DrawnRooms">The slots of the drawn rooms.</param>
/// <param name="DrawnRoomCount">The number of drawn rooms.</param>
/// <param name="CameraPosition">Where the camera stood.</param>
/// <param name="CameraTarget">The point that the camera looked at.</param>
/// <param name="Heading">The direction that the camera looked toward.</param>
/// <param name="Pitch">How far the camera looked down.</param>
/// <param name="Distance">The distance of the camera from its target.</param>
/// <param name="FieldOfView">The vertical field of view.</param>
/// <param name="Width">The width of the picture.</param>
/// <param name="Height">The height of the picture.</param>
/// <param name="Shading">How the faces were shaded.</param>
/// <param name="Image">The name of the attached picture.</param>
/// <param name="Fingerprint">The fingerprint of the picture.</param>
public sealed record LookResult(
    [property: Description("The slot of the room that the look started from (the framed room, or the room whose open space holds the camera or else the target), or null when the open space of no room holds either and every room was drawn.")] int? Room,
    [property: Description("The name of that room, or null.")] string? RoomName,
    [property: Description("The slots of the rooms that were drawn, those inside the view, in slot order; at most 64 are listed.")] IReadOnlyList<int> DrawnRooms,
    [property: Description("The number of rooms that were drawn, also those past the 64 listed.")] int DrawnRoomCount,
    [property: Description("Where the camera stood, in world units.")] WorldPoint CameraPosition,
    [property: Description("The point that the camera looked at, in the middle of the picture, in world units.")] WorldPoint CameraTarget,
    [property: Description("The direction that the camera looked toward, in degrees from 0 (toward +Z) turning toward +X (90). Pass it back with target, pitch and distance to turn around the same point.")] float Heading,
    [property: Description("How far the camera looked down, in degrees from -90 to 90.")] float Pitch,
    [property: Description("The distance of the camera from its target, in world units.")] float Distance,
    [property: Description("The vertical field of view, in degrees.")] float FieldOfView,
    [property: Description("The width of the picture, in pixels.")] int Width,
    [property: Description("The height of the picture, in pixels.")] int Height,
    [property: Description("How the faces of the rooms were shaded.")] LookShading Shading,
    [property: Description("The name of the PNG picture attached to this answer. It is drawn offscreen with a camera of its own: the view and the selection of the user did not move.")] string Image,
    [property: Description("The fingerprint of the pixels of the picture; it changes when what the picture shows changes.")] string Fingerprint);

/// <summary>The answer of <c>view.look</c> together with its picture.</summary>
/// <param name="Result">The answer.</param>
/// <param name="Png">The picture, as a PNG file.</param>
public sealed record LookAnswer(LookResult Result, ReadOnlyMemory<byte> Png);
