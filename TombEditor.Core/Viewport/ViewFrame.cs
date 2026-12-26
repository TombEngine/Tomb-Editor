using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Viewport;

/// <summary>What the 3D view shows: its last drawn frame and where the pointer was.</summary>
/// <param name="Level">The level.</param>
/// <param name="View">What the frame was drawn with.</param>
/// <param name="CameraMode">Which camera the frame was drawn with.</param>
/// <param name="Pivot">The point that the orbit camera turns around, in world units, or <see langword="null"/> for the other cameras.</param>
/// <param name="Mode">The mode of the editor.</param>
/// <param name="Options">The display options that are on.</param>
/// <param name="Pointer">Where the pointer is or left the view, or <see langword="null"/> when it was not in it yet.</param>
/// <param name="Rest">Where the pointer rested or clicked last, or <see langword="null"/> when it did not yet.</param>
/// <param name="IsAiming">Whether the user flew with the camera and has not clicked or selected anything since.</param>
/// <param name="IsSelectionInView">Whether a selected object or sector is in the picture, or <see langword="null"/> when none is selected.</param>
public sealed record ViewFrame(
    Level Level,
    ViewSnapshot View,
    ViewCameraMode CameraMode,
    Vector3? Pivot,
    EditorMode Mode,
    IReadOnlyList<ViewOption> Options,
    ViewPointer? Pointer,
    ViewPointer? Rest,
    bool IsAiming,
    bool? IsSelectionInView);

/// <summary>A face of a room that a ray hits.</summary>
/// <param name="Room">The room.</param>
/// <param name="Sector">The sector of the room.</param>
/// <param name="Face">The face.</param>
/// <param name="Distance">The distance from the start of the ray, in world units.</param>
public sealed record ViewFaceHit(Room Room, VectorInt2 Sector, SectorFace Face, float Distance);

/// <summary>An object that a ray hits.</summary>
/// <param name="Object">The object.</param>
/// <param name="Distance">The distance from the start of the ray, in world units.</param>
public sealed record ViewObjectHit(ObjectInstance Object, float Distance);

/// <summary>What a ray hits.</summary>
/// <param name="Object">The object that it hits first, or <see langword="null"/> when a face or nothing is first.</param>
/// <param name="Face">The face that it hits first, which is behind the object when there is one, or <see langword="null"/> when it hits none.</param>
public readonly record struct ViewHit(ViewObjectHit? Object, ViewFaceHit? Face);

/// <summary>A place to mark in a picture of the view.</summary>
/// <param name="Position">The place, in pixels of the picture.</param>
/// <param name="Label">The text beside it.</param>
public readonly record struct ViewMark(Vector2 Position, string Label);
