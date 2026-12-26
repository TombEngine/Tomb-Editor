#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombEditor.Commands.Objects;
using TombEditor.Viewport;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Commands.Navigation;

/// <summary>What <c>view.current</c> answers: what the user sees in the 3D view now.</summary>
/// <param name="Camera">The camera.</param>
/// <param name="Mode">The mode of the editor.</param>
/// <param name="SelectedRoom">The slot of the selected room.</param>
/// <param name="Shown">The display options that are on.</param>
/// <param name="Width">The width of the view.</param>
/// <param name="Height">The height of the view.</param>
/// <param name="Middle">What is in the middle of the view.</param>
/// <param name="Pointer">What the pointer is on.</param>
/// <param name="Rest">What the pointer rested on.</param>
/// <param name="Aiming">Whether the user points with the camera since a flight.</param>
/// <param name="SelectionInView">Whether the selection is in the picture.</param>
/// <param name="Points">What is at the places that were asked for.</param>
/// <param name="Faces">The faces that fill the view.</param>
/// <param name="MoreFaces">The number of faces after those.</param>
/// <param name="Fingerprint">The fingerprint of the view.</param>
/// <param name="Image">The name of the picture.</param>
/// <param name="ImageWidth">The width of the picture.</param>
/// <param name="ImageHeight">The height of the picture.</param>
public sealed record CurrentViewResult(
    [property: Description("The camera of the view.")] SeenCamera Camera,
    [property: Description("The mode of the editor: geometry (the colors of the sector kinds), faceEdit (the textures), lighting or objectPlacement.")] EditorMode Mode,
    [property: Description("The slot of the selected room, from which the rooms are drawn.")] int SelectedRoom,
    [property: Description("The display options that are on: allRooms or portals (which rooms are drawn besides the selected one; with neither only that room), hiddenRoomsFaded, moveables, statics, importedGeometry, importedGeometryNotPicked (it is drawn, but the pointer and this command pass through it), otherObjects (lights, cameras, sinks, sound sources), ghostBlocks, volumes, horizon, lightingOnWhite, transparentFacesHidden, slideDirections, illegalSlopes, seamCracks.")] IReadOnlyList<ViewOption> Shown,
    [property: Description("The width of the view, in pixels.")] int Width,
    [property: Description("The height of the view, in pixels.")] int Height,
    [property: Description("What the camera points at: the ray through the middle of the view. In fly mode, and after it while aiming is true, this is what the user means by this and here.")] SeenPlace Middle,
    [property: Description("What the mouse is on, or what it left the view at. On its way to another window it crosses the view, so a place near the edge says little: read rest then. Null when the mouse was not in the view yet.")] SeenPointer? Pointer,
    [property: Description("The place where the mouse last stopped for a moment or clicked in the view, which is most often what the user means by this and here when aiming is false and nothing in the view is selected. Null when there is none yet, or when it is the place of pointer.")] SeenPointer? Rest,
    [property: Description("Whether the user left fly mode, as they do to write to you, and has neither clicked nor selected anything since. They still point with the camera then, also when they turned it a little: read middle.")] bool Aiming,
    [property: Description("Whether the selected object or a selected sector is in the picture, also behind a wall. False means that the user looks at something else than what they selected. Null when no object and no sector is selected; view.selection names them.")] bool? SelectionInView,
    [property: Description("What is at the points that you asked for, in their order; null without points.")] IReadOnlyList<SeenPlace>? Points,
    [property: Description("The faces that fill the most of the view, the largest first, as a coarse grid of rays finds them. Objects in front of them are not taken into account.")] IReadOnlyList<SeenFaceShare> Faces,
    [property: Description("The number of faces that the grid found after those listed.")] int MoreFaces,
    [property: Description("The fingerprint of the camera and of what the view shows, without the pointer; it changes when they do.")] string Fingerprint,
    [property: Description("The name of the PNG picture attached to this answer; left out without picture.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Image = null,
    [property: Description("The width of the picture, in pixels; left out without picture.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? ImageWidth = null,
    [property: Description("The height of the picture, in pixels; left out without picture.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? ImageHeight = null);

/// <summary>The camera of the 3D view, in the same meaning whichever camera the view shows the level with.</summary>
/// <param name="Kind">Which camera it is.</param>
/// <param name="Position">Where the camera stands.</param>
/// <param name="Direction">Where it looks.</param>
/// <param name="Heading">The direction on the map.</param>
/// <param name="Pitch">How far it looks down.</param>
/// <param name="Roll">How far it is tilted.</param>
/// <param name="FieldOfView">The vertical field of view.</param>
/// <param name="Pivot">The point that the orbit camera turns around.</param>
/// <param name="PivotDistance">The distance to that point.</param>
/// <param name="Room">The room that the camera is in.</param>
/// <param name="RoomName">The name of that room.</param>
/// <param name="X">The X of the sector.</param>
/// <param name="Z">The Z of the sector.</param>
public sealed record SeenCamera(
    [property: Description("Which camera shows the view: orbit (the normal one, which turns around its pivot), fly (the fly mode) or preview (the preview of a camera or a flyby of the level). The other fields mean the same for all of them.")] ViewCameraMode Kind,
    [property: Description("Where the camera stands, in world units.")] WorldPoint Position,
    [property: Description("The direction that the camera looks toward, of length 1.")] SeenDirection Direction,
    [property: Description("The direction that the camera looks toward on the map (yaw), in degrees from 0 up to 360, counted as view.look counts it: 0 toward +Z (north: the higher z), 90 toward +X (east), 180 toward -Z, 270 toward -X.")] float Heading,
    [property: Description("How far the camera looks down, in degrees from -90 (straight up) to 90 (straight down); 0 is level.")] float Pitch,
    [property: Description("How far the camera is tilted to its right side, in degrees; 0 except in the preview of a flyby camera with a roll.")] float Roll,
    [property: Description("The vertical field of view, in degrees.")] float FieldOfView,
    [property: Description("Only for the orbit camera, null for the others: the point that it turns around, as view.focus answers it in cameraTarget. It lies on the line of sight, but it is not what the user looks at: a wall can stand before it, or it hangs in the air. What the user looks at is in middle.")] WorldPoint? Pivot,
    [property: Description("The distance of the camera from its pivot, in world units, as cameraDistance of view.focus; null without a pivot.")] float? PivotDistance,
    [property: Description("The slot of the room whose open space the camera is in, as space.at finds it, or null when it is in none (in the normal view it often hovers outside).")] int? Room,
    [property: Description("The name of that room, or null.")] string? RoomName,
    [property: Description("The X of the sector of that room, or null.")] int? X,
    [property: Description("The Z of the sector of that room, or null.")] int? Z);

/// <summary>A direction in the world.</summary>
/// <param name="X">The part along X.</param>
/// <param name="Y">The part along Y.</param>
/// <param name="Z">The part along Z.</param>
public sealed record SeenDirection(
    [property: Description("The part along +X (east).")] float X,
    [property: Description("The part upward.")] float Y,
    [property: Description("The part along +Z (north).")] float Z);

/// <summary>What is seen first at a place of the view.</summary>
public enum SeenKind
{
    /// <summary>Nothing of the level.</summary>
    Nothing,

    /// <summary>A face of a room.</summary>
    Face,

    /// <summary>An object, with a face behind it or not.</summary>
    Object
}

/// <summary>What is at a place of the view.</summary>
/// <param name="X">The place from the left.</param>
/// <param name="Y">The place from the top.</param>
/// <param name="Ray">The direction of the ray.</param>
/// <param name="First">What is seen first.</param>
/// <param name="Object">The object in front.</param>
/// <param name="Face">The face.</param>
/// <param name="FaceBehind">The face behind a face that lets the view through.</param>
public sealed record SeenPlace(
    [property: Description("The place from the left edge of the view, in pixels.")] float X,
    [property: Description("The place from the top edge of the view, in pixels.")] float Y,
    [property: Description("The direction from the camera through this place, of length 1.")] SeenDirection Ray,
    [property: Description("What is seen first there: face, object, or nothing.")] SeenKind First,
    [property: Description("The object that is seen first, or null. The user may mean it or the face behind it.")] SeenObject? Object,
    [property: Description("The face that is seen first, or the one behind the object; null when there is none.")] SeenFace? Face,
    [property: Description("Only when the face lies in a portal (a water surface, for example) or is invisible: the next face behind it, which can be what the user sees through it. Null otherwise.")] SeenFace? FaceBehind);

/// <summary>A place where the pointer was.</summary>
/// <param name="Inside">Whether it is still there.</param>
/// <param name="SecondsAgo">How long ago it came there.</param>
/// <param name="ViewChanged">Whether the view changed since.</param>
/// <param name="LevelChanged">Whether the level changed since.</param>
/// <param name="From">Where the camera stood then.</param>
/// <param name="Place">What is there.</param>
public sealed record SeenPointer(
    [property: Description("Whether the mouse is in the view and on this place now.")] bool Inside,
    [property: Description("How many seconds ago the mouse came to this place, or left the view from it.")] double SecondsAgo,
    [property: Description("Whether the camera, the size of the view or the selected room changed since. The place then keeps the ray of that moment, so it still names what the mouse was on, which can be out of view now.")] bool ViewChanged,
    [property: Description("Whether something in the level changed since, by the user or by you: what the ray hits now can differ from what the user saw.")] bool LevelChanged,
    [property: Description("Where the camera stood at that moment, in world units; null when the view did not change since.")] WorldPoint? From,
    [property: Description("What the ray through the place hits.")] SeenPlace Place);

/// <summary>An object that is seen.</summary>
/// <param name="Summary">The object with its address.</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room.</param>
/// <param name="Point">Where the ray hits it.</param>
/// <param name="Distance">How far that is.</param>
public sealed record SeenObject(
    [property: Description("The object, with its address (its room and its index in objects.list of that room).")] ObjectSummary Summary,
    [property: Description("The fingerprint of the object list of that room, which addresses the object together with the room and the index.")] string Fingerprint,
    [property: Description("The point where the ray hits the object, in world units.")] WorldPoint Point,
    [property: Description("The distance of that point from the camera, in world units.")] float Distance);

/// <summary>A face that is seen.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="RoomName">The name of the room.</param>
/// <param name="X">The X of the sector.</param>
/// <param name="Z">The Z of the sector.</param>
/// <param name="Face">The face.</param>
/// <param name="Point">Where the ray hits it.</param>
/// <param name="Distance">How far that is.</param>
/// <param name="InPortal">Whether the face lies in a portal.</param>
/// <param name="Texture">The texture of the face.</param>
public sealed record SeenFace(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The name of the room.")] string RoomName,
    [property: Description("The X of the sector, in sectors from the corner of the room.")] int X,
    [property: Description("The Z of the sector, in sectors from the corner of the room.")] int Z,
    [property: Description("The face, with the names that sectors.get and textures.apply-faces use, such as floor, floor_Triangle2 or wall_PositiveX_QA.")] SectorFace Face,
    [property: Description("The point where the ray hits the face, in world units.")] WorldPoint Point,
    [property: Description("The distance of that point from the camera, in world units.")] float Distance,
    [property: Description("Whether the face lies in the opening of a portal, such as the surface of water.")] bool InPortal,
    [property: Description("The texture of the face as sectors.get answers it, with its area; null when the face has none.")] FaceTexture? Texture);

/// <summary>A face with the part of the view that it fills.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The X of the sector.</param>
/// <param name="Z">The Z of the sector.</param>
/// <param name="Face">The face.</param>
/// <param name="Percent">The part of the view.</param>
public sealed record SeenFaceShare(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The X of the sector.")] int X,
    [property: Description("The Z of the sector.")] int Z,
    [property: Description("The face.")] SectorFace Face,
    [property: Description("The part of the view that the face fills, in percent, about.")] float Percent);
