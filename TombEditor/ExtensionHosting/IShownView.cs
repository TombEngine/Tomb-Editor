#nullable enable

using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// What a picture of the level shows. A value that is missing is the one of the view.
/// </summary>
/// <param name="Size">The size in pixels.</param>
/// <param name="Camera">What the camera turns around, its angles (<see cref="Camera.RotationX"/> and <see cref="Camera.RotationY"/>) and its distance.</param>
/// <param name="Rooms">The rooms.</param>
/// <param name="Mode">The mode whose look the picture has.</param>
/// <param name="WithHelpers">Whether the picture has what the view shows only for the work.</param>
internal sealed record PictureOrder(Size Size, (Vector3 Target, Vector2 Rotation, float Distance)? Camera, IReadOnlyList<Room>? Rooms, EditorMode? Mode, bool WithHelpers)
{
    /// <summary>Gets the vertical field of view in radians.</summary>
    public float? FieldOfView { get; init; }

    /// <summary>Gets how many portals deep the rooms behind the given ones are shown too, or <see langword="null"/> for none of them.</summary>
    public int? PortalDepth { get; init; }

    /// <summary>Gets the contents.</summary>
    public ViewContents? Contents { get; init; }
}

/// <summary>
/// The 3D view as <see cref="LevelView"/> uses it, on the UI thread while a level is open.
/// </summary>
internal interface IShownView
{
    /// <summary>Gets the camera that the view shows, or <see langword="null"/> before there is one.</summary>
    Camera? Camera { get; }

    /// <summary>Gets what the view shows.</summary>
    ViewState State { get; }

    /// <summary>Gets a value indicating whether the camera is free: the user does not fly, and no preview runs.</summary>
    bool CanMoveCamera { get; }

    /// <summary>Puts the camera somewhere at once.</summary>
    /// <param name="target">The point that it turns around.</param>
    /// <param name="rotation">The angles of the camera (<see cref="Camera.RotationX"/> and <see cref="Camera.RotationY"/>).</param>
    /// <param name="distance">The distance from the point.</param>
    void PlaceCamera(Vector3 target, Vector2 rotation, float distance);

    /// <summary>Has the camera turn around another point; it glides there when the user wants that.</summary>
    /// <param name="target">The point.</param>
    void AimCamera(Vector3 target);

    /// <summary>Finds what is at a point of the view.</summary>
    /// <param name="point">The point, from 0 to 1.</param>
    /// <param name="targets">What is looked for.</param>
    /// <param name="extension">The id of the extension that asks.</param>
    /// <returns>What is there, or <see langword="null"/>.</returns>
    ToolPoint? FindAt(Vector2 point, ToolTargets targets, string extension);

    /// <summary>Finds what rays hit.</summary>
    /// <param name="rays">The rays, with directions of the length 1.</param>
    /// <param name="room">The only room to look in, or <see langword="null"/> for the ones that the view shows.</param>
    /// <param name="targets">What is looked for.</param>
    /// <param name="extension">The id of the extension that asks.</param>
    /// <returns>What each ray hits, or <see langword="null"/> for nothing.</returns>
    ToolPoint?[] Find(IReadOnlyList<Ray> rays, Room? room, ToolTargets targets, string extension);

    /// <summary>Draws a picture of the level and leaves the view as it is.</summary>
    /// <param name="order">What to draw.</param>
    /// <returns>The picture, or <see langword="null"/> when the view cannot draw.</returns>
    ExtensionPicture? Draw(PictureOrder order);
}
