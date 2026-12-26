using System;
using System.Numerics;

namespace TombEditor.Viewport;

/// <summary>A place where the pointer was in the 3D view.</summary>
/// <param name="Pixel">The place, in pixels from the top left corner of the view.</param>
/// <param name="View">What the view showed while the pointer was there.</param>
/// <param name="Time">When the pointer came there.</param>
/// <param name="Inside">Whether the pointer is still there.</param>
public readonly record struct ViewPointer(Vector2 Pixel, ViewSnapshot View, DateTimeOffset Time, bool Inside);
