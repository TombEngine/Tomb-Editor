#nullable enable

using System;
using System.Numerics;

namespace TombLib.Graphics;

/// <summary>
/// The handles that resize a box, which the gizmo draws and picks: one on each side, counted X, -X, Y, -Y, Z, -Z, and then one on each corner. A side changes one length of the box. A corner changes the
/// two that lie flat, X and Z, because a pointer goes only two ways at once.
/// </summary>
public readonly struct GizmoBox
{
    /// <summary>The number of handles.</summary>
    public const int HandleCount = SideCount + 8;

    private const int SideCount = 6;

    // How near a handle on a side comes to the middle of the box, in cubes.
    private const float SideDistance = 3.0f;

    private readonly Vector3 _half;
    private readonly float _cubeSize;
    private readonly float _tipStart;
    private readonly float _tipEnd;

    internal GizmoBox(Vector3 size, GizmoAxes axes, float gizmoSize, float coneSize, float cubeSize)
    {
        _half = size * 0.5f;
        _cubeSize = cubeSize;
        Axes = axes;

        // The rings and the tips of the arrows are here, and a cube among them could not be seen or grabbed.
        var arrow = new GizmoArrow(Vector3.Zero, Vector3.UnitX, gizmoSize, coneSize);
        _tipStart = Math.Min(gizmoSize, arrow.BaseCenter.X) - cubeSize;
        _tipEnd = arrow.Apex.X + cubeSize;
    }

    /// <summary>Gets the axes of the box.</summary>
    public GizmoAxes Axes { get; }

    /// <summary>Gets the mode of the gizmo while a handle is dragged.</summary>
    /// <param name="index">The handle.</param>
    public static GizmoMode GetMode(int index) => GizmoMode.FirstBoxHandle + (byte)index;

    /// <summary>Tells whether a handle is on a corner; otherwise it is on a side.</summary>
    /// <param name="index">The handle.</param>
    public static bool IsCorner(int index) => index >= SideCount;

    /// <summary>Gets the lengths that a handle changes.</summary>
    /// <param name="index">The handle.</param>
    /// <returns>For each axis of the box 1 when the end along the axis moves, -1 when the other end does, and 0 when the length stays.</returns>
    public static Vector3 GetOutward(int index) => IsCorner(index) ? GetPlace(index) with { Y = 0.0f } : GetPlace(index);

    /// <summary>
    /// Tells whether a handle is there. A narrow box has none on its corners, as they would crowd the ones on its sides, and a flat one has only the upper ones, which do the same as the lower ones.
    /// </summary>
    /// <param name="index">The handle.</param>
    public bool HasHandle(int index)
        => !IsCorner(index) || (Math.Min(_half.X, _half.Z) >= _cubeSize * SideDistance && (_half.Y >= _cubeSize || GetPlace(index).Y > 0.0f));

    /// <summary>Gets the length of the edges of the cube that is the handle.</summary>
    /// <param name="index">The handle.</param>
    public float GetCubeSize(int index) => IsCorner(index) ? _cubeSize * 0.75f : _cubeSize;

    /// <summary>Gets the place on the box that a handle belongs to.</summary>
    /// <param name="index">The handle.</param>
    /// <returns>The way from the middle of the box, in the world.</returns>
    public Vector3 GetAnchor(int index) => Axes.ToWorld(GetPlace(index) * _half);

    /// <summary>Gets the middle of a handle. It is on the box, or further out where it could not be grabbed there.</summary>
    /// <param name="index">The handle.</param>
    /// <returns>The way from the middle of the box, in the world.</returns>
    public Vector3 GetHandle(int index) => Axes.ToWorld(GetHandleShift(index));

    // Along the axes of the box.
    internal Vector3 GetHandleShift(int index)
    {
        Vector3 place = GetPlace(index);

        if (IsCorner(index))
            return place * _half;

        // The cubes of a small box would cover it, and each other.
        float distance = Math.Max(_half[index / 2], _cubeSize * SideDistance);

        return place * (distance > _tipStart && distance < _tipEnd ? _tipEnd : distance);
    }

    private static Vector3 GetPlace(int index)
    {
        if (IsCorner(index))
        {
            int corner = index - SideCount;

            return new((corner & 1) == 0 ? 1.0f : -1.0f, (corner & 2) == 0 ? 1.0f : -1.0f, (corner & 4) == 0 ? 1.0f : -1.0f);
        }

        Vector3 place = Vector3.Zero;
        place[index / 2] = index % 2 == 0 ? 1.0f : -1.0f;

        return place;
    }
}
