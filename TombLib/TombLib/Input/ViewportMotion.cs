#nullable enable

using System;
using System.Drawing;
using System.Numerics;
using TombLib.Graphics;

namespace TombLib.Input;

/// <summary>Converts viewport pixel motion to camera movement using the vertical field of view.</summary>
public static class ViewportMotion
{
    /// <summary>Returns the camera delta and the client position to use after crossing a viewport edge.</summary>
    public static (Vector2 Delta, Point Position) Calculate(Point current, Point previous, Size viewport, bool wrap)
    {
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return (Vector2.Zero, current);

        var delta = new Vector2(current.X - previous.X, current.Y - previous.Y);
        var position = current;

        if (wrap)
        {
            position.X = Wrap(current.X, viewport.Width);
            position.Y = Wrap(current.Y, viewport.Height);
            delta.X = WrappedDelta(current.X, previous.X, viewport.Width);
            delta.Y = WrappedDelta(current.Y, previous.Y, viewport.Height);
        }

        return (delta / viewport.Height, position);
    }

    /// <summary>Applies an object preview drag. Control and Shift together zoom and pan in that order.</summary>
    public static void Navigate(ArcBallCamera camera, Vector2 delta, PointerButtons button, EditorKey modifiers,
        float rotationSpeed, float zoomSpeed, float panSpeed)
    {
        bool shift = (modifiers & EditorKey.Shift) != 0;

        if (button == PointerButtons.Right)
        {
            if ((modifiers & EditorKey.Control) != 0)
                camera.Zoom(-delta.Y * zoomSpeed);
            else if (!shift)
                camera.Rotate(delta.X * rotationSpeed, -delta.Y * rotationSpeed);
        }

        if (button == PointerButtons.Middle || (button == PointerButtons.Right && shift))
            camera.MoveCameraPlane(new Vector3(delta, 0.0f) * panSpeed);
    }

    /// <summary>Returns movement in the free camera's local axes, independent of how often the viewport renders.</summary>
    public static Vector3 FlightDelta(TimeSpan elapsed, float speed, EditorKey modifiers, Func<EditorKey, bool> pressed)
    {
        // Limit catch-up after a stall so a delayed tick cannot jump across the level.
        const float unitsPerSecond = 500.0f;
        float distance = (float)(Math.Clamp(elapsed.TotalSeconds, 0.0, 0.1) * speed * unitsPerSecond);

        if ((modifiers & EditorKey.Shift) != 0)
            distance *= 2.0f;
        else if ((modifiers & EditorKey.Control) != 0)
            distance *= 0.5f;

        float Axis(EditorKey positive, EditorKey negative) =>
            (pressed(positive) ? distance : 0.0f) - (pressed(negative) ? distance : 0.0f);

        return new Vector3(Axis(EditorKey.A, EditorKey.D), Axis(EditorKey.E, EditorKey.Q), Axis(EditorKey.S, EditorKey.W));
    }

    private static int Wrap(int coordinate, int extent)
    {
        if (extent <= 2 || (coordinate > 0 && coordinate < extent - 1))
            return coordinate;

        int period = extent - 2;
        int offset = (coordinate - 1) % period;
        return 1 + (offset < 0 ? offset + period : offset);
    }

    private static float WrappedDelta(int current, int previous, int extent)
    {
        float delta = current - previous;

        // A fast drag between two interior pixels cannot be a cursor warp on this axis.
        if (Math.Abs(delta) < extent * 0.5f || (previous > 0 && previous < extent - 1 && current > 0 && current < extent - 1))
            return delta;

        // A native move can combine the cursor warp with real movement after the crossing.
        delta = current - Wrap(previous, extent);
        return Math.Abs(delta) < extent * 0.5f ? delta : 0.0f;
    }
}
