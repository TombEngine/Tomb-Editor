#nullable enable

using System;
using System.Numerics;

namespace TombLib.Graphics;

/// <summary>
/// The handles that resize a box, which the gizmo draws and picks: one on each side, counted X, -X, Y, -Y, Z, -Z.
/// </summary>
public readonly struct GizmoBox
{
    /// <summary>The number of handles.</summary>
    public const int HandleCount = 6;

    // How near a handle comes to the middle of the box, in cubes.
    private const float SideDistance = 3.0f;

    private readonly Vector3 _half;
    private readonly float _nearest;
    private readonly float _tipStart;
    private readonly float _tipEnd;

    internal GizmoBox(Vector3 size, GizmoAxes axes, float gizmoSize, float coneSize, float cubeSize)
    {
        _half = size * 0.5f;
        _nearest = cubeSize * SideDistance;
        Axes = axes;

        // The rings and the tips of the arrows are here, and a cube among them could not be seen or grabbed.
        var arrow = new GizmoArrow(Vector3.Zero, Vector3.UnitX, gizmoSize, coneSize);
        _tipStart = Math.Min(gizmoSize, arrow.BaseCenter.X) - cubeSize;
        _tipEnd = arrow.Apex.X + cubeSize;
    }

    /// <summary>Gets the axes of the box.</summary>
    public GizmoAxes Axes { get; }

    /// <summary>Gets the mode of the gizmo while a handle is dragged.</summary>
    /// <param name="side">The side of the handle.</param>
    public static GizmoMode GetMode(int side) => GizmoMode.FirstBoxHandle + (byte)side;

    /// <summary>Gets the direction in which a side looks.</summary>
    /// <param name="side">The side.</param>
    /// <returns>The direction along the axes of the box.</returns>
    public static Vector3 GetOutward(int side)
    {
        Vector3 outward = Vector3.Zero;
        outward[side / 2] = side % 2 == 0 ? 1.0f : -1.0f;

        return outward;
    }

    /// <summary>Gets the middle of a side.</summary>
    /// <param name="side">The side.</param>
    /// <returns>The way from the middle of the box, in the world.</returns>
    public Vector3 GetAnchor(int side) => Axes.ToWorld(GetOutward(side) * _half);

    /// <summary>Gets the middle of a handle. It is on the side, or further out where it could not be grabbed there.</summary>
    /// <param name="side">The side of the handle.</param>
    /// <returns>The way from the middle of the box, in the world.</returns>
    public Vector3 GetHandle(int side) => Axes.ToWorld(GetHandleShift(side));

    // Along the axes of the box.
    internal Vector3 GetHandleShift(int side)
    {
        // The cubes of a small box would cover it, and each other.
        float distance = Math.Max(_half[side / 2], _nearest);

        return GetOutward(side) * (distance > _tipStart && distance < _tipEnd ? _tipEnd : distance);
    }
}
