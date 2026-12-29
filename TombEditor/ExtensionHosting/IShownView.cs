#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombEditor.Extensions;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// The 3D view as <see cref="LevelView"/> uses it, on the UI thread while a level is open.
/// </summary>
internal interface IShownView
{
    /// <summary>Gets the camera that the view shows, or <see langword="null"/> before there is one.</summary>
    Camera? Camera { get; }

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
}
