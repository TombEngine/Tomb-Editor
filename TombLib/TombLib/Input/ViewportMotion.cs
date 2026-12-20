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

        if (Math.Abs(delta) < extent * 0.5f)
            return delta;

        // A native move can combine the cursor warp with real movement after the crossing.
        delta = current - Wrap(previous, extent);
        return Math.Abs(delta) < extent * 0.5f ? delta : 0.0f;
    }
}
