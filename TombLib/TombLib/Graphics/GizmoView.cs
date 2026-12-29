#nullable enable

using System;
using System.Numerics;

namespace TombLib.Graphics;

/// <summary>
/// The view that a gizmo is drawn in with the same size on the screen from every distance. The sizes of the gizmo then count tenths of a pixel instead of units of the world.
/// </summary>
/// <param name="viewProjection">The matrix of the view.</param>
/// <param name="eye">The place of the viewer in the world.</param>
/// <param name="viewportSize">The size of the view in pixels.</param>
/// <param name="displayScale">The scaling of the display, 1 for 100%.</param>
public readonly struct GizmoView(in Matrix4x4 viewProjection, Vector3 eye, Vector2 viewportSize, float displayScale)
{
    // A gizmo of the default size is as large as it was in the level at a usual distance.
    private const float PixelsPerUnit = 0.1f;

    // In a view that is smaller than this, the gizmo shrinks with it.
    private const float FullViewport = 640.0f;

    private readonly PixelSize _pixels = new(viewProjection, viewportSize.Y);
    private readonly float _pixelsPerUnit = PixelsPerUnit * Math.Min(displayScale, Math.Min(viewportSize.X, viewportSize.Y) / FullViewport);

    /// <summary>Gets the place of the viewer in the world.</summary>
    public Vector3 Eye { get; } = eye;

    /// <summary>Gets the length in the world of one unit of the sizes of the gizmo.</summary>
    /// <param name="position">The place in the world.</param>
    /// <returns>The length, or 0 behind the viewer.</returns>
    public float GetLength(Vector3 position) => _pixels.At(position) * _pixelsPerUnit;
}
