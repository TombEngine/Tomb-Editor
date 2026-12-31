using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// What the 3D view shows at the moment and how large it is (<see cref="ILevelView.State"/>). A copy, which does not follow later changes.
/// </summary>
/// <param name="Width">The width in pixels, or 0 while the view has no size.</param>
/// <param name="Height">The height in pixels, or 0 while the view has no size.</param>
[Experimental(ExperimentalTypes.Tools)]
public sealed record ViewState(int Width, int Height)
{
    /// <summary>
    /// Gets where the mouse is in the view, for <see cref="ILevelView.FindAt"/>: 0, 0 is the upper left corner and 1, 1 the lower right one. It is <see langword="null"/> while the mouse is not over the view and while the user flies or
    /// watches a preview.
    /// </summary>
    public Vector2? Pointer { get; init; }

    /// <summary>Gets the angle in degrees that the view covers from its upper to its lower edge.</summary>
    public float FieldOfView { get; init; }

    /// <summary>Gets which contents the settings of the view show.</summary>
    public ViewContents Contents { get; init; }

    /// <summary>Gets what moves the camera.</summary>
    public ViewCameraKind CameraKind { get; init; }
}

/// <summary>
/// What moves the camera of the 3D view. A later version can add some.
/// </summary>
[Experimental(ExperimentalTypes.Tools)]
public enum ViewCameraKind
{
    /// <summary>The camera turns around the point that it looks at. Only this one can be moved with <see cref="ILevelView"/>.</summary>
    Orbit,

    /// <summary>The user flies through the level.</summary>
    Flight,

    /// <summary>The view shows what a camera or a flyby of the level sees.</summary>
    Preview
}

/// <summary>
/// The kinds of contents that the 3D view can show or hide. The faces of the rooms are always shown. A later version can add some.
/// </summary>
[Flags]
[Experimental(ExperimentalTypes.Tools)]
public enum ViewContents
{
    /// <summary>Only the rooms.</summary>
    None = 0,

    /// <summary>The moveables.</summary>
    Moveables = 1,

    /// <summary>The static meshes.</summary>
    Statics = 2,

    /// <summary>The imported geometry.</summary>
    ImportedGeometry = 4,

    /// <summary>The ghost blocks.</summary>
    GhostBlocks = 8,

    /// <summary>The volumes.</summary>
    Volumes = 16,

    /// <summary>The sprites, and the signs of cameras, lights, sound sources and other objects without a model.</summary>
    OtherObjects = 32,

    /// <summary>The sky.</summary>
    Sky = 64,

    /// <summary>The names of the rooms.</summary>
    RoomNames = 128
}
