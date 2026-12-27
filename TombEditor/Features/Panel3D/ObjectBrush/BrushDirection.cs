#nullable enable

using System;
using System.Numerics;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>The direction that the pointer moves in over the floor, for objects that look along the way of the brush. It turns smoothly, so a trembling pointer does not swing it around.</summary>
internal sealed class BrushDirection
{
    // How much of the way to the new direction one move turns.
    private const float Turn = 0.35f;

    // A shorter way has no direction yet. It is the square of a tenth of a world unit.
    private const float ShortestWaySquared = 0.01f;

    /// <summary>Gets or sets the direction, in degrees from 0 to 360, or <see langword="null"/> before the pointer moved.</summary>
    public float? Angle { get; set; }

    /// <summary>Turns toward the way between two points.</summary>
    /// <param name="from">Where the way starts, in the world.</param>
    /// <param name="to">Where the pointer is, in the world.</param>
    public void Follow(Vector3 from, Vector3 to)
    {
        var way = new Vector2(to.X - from.X, to.Z - from.Z);

        if (way.LengthSquared() <= ShortestWaySquared)
            return;

        float angle = Normalize((float)(Math.Atan2(way.X, way.Y) * (180.0f / Math.PI)));

        if (Angle is { } last)
        {
            // The shorter way around, from -180 to 180.
            float difference = (angle - last + 540.0f) % 360.0f - 180.0f;

            angle = Normalize(last + difference * Turn);
        }

        Angle = angle;
    }

    private static float Normalize(float angle)
        => (angle % 360.0f + 360.0f) % 360.0f;
}
