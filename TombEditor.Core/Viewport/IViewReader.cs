using System.Collections.Generic;
using TombLib;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;

namespace TombEditor.Viewport;

/// <summary>
/// Reads what the 3D view shows to the user, for whoever has to know what the user looks at. Nothing here moves the camera, the selection or the pointer, and nothing changes the level.
/// Every member runs on the UI thread, where no frame is drawn between two calls of one piece of work.
/// </summary>
public interface IViewReader
{
    /// <summary>Reads the last drawn frame.</summary>
    /// <returns>The frame, or <see langword="null"/> when no 3D view is showing: the 2D map is open, the window is minimized, or nothing was drawn yet.</returns>
    ViewFrame? Read();

    /// <summary>Finds what a ray hits in the rooms that the view draws, by the rules by which the pointer picks (without the handles of the gizmo).</summary>
    /// <param name="ray">The ray, in world units.</param>
    /// <returns>The object in front and the face.</returns>
    ViewHit Pick(Ray ray);

    /// <summary>Finds the face that a ray hits first, past any object.</summary>
    /// <param name="ray">The ray, in world units.</param>
    /// <returns>The face, or <see langword="null"/> when the ray hits none.</returns>
    ViewFaceHit? PickFace(Ray ray);

    /// <summary>Draws the last frame again on a surface of its own: the same camera, mode, options and selection.</summary>
    /// <param name="device">The graphics device of the calling thread.</param>
    /// <param name="width">The width of the picture, in pixels.</param>
    /// <param name="height">The height of the picture, in pixels.</param>
    /// <param name="marks">The labels to write into the picture.</param>
    /// <returns>The picture, opaque.</returns>
    ImageC Draw(IRhiDevice device, int width, int height, IReadOnlyList<ViewMark> marks);
}
