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

    // The flat squares, in cubes. The one that is picked is as thick as a cube, so it can also be grabbed at its edge.
    private const float SquareWidth = 1.9f;
    private const float SquareThickness = 0.3f;

    private readonly Vector3 _center;
    private readonly GizmoView? _view;
    private readonly float _cubeSize;
    private readonly Vector3 _half;
    private readonly float _nearest;
    private readonly float _tipStart;
    private readonly float _tipEnd;

    internal GizmoBox(Vector3 center, Vector3 size, GizmoAxes axes, in GizmoSizes sizes)
    {
        float cubeSize = sizes.ScaleCube;

        _center = center;
        _view = sizes.View;
        _cubeSize = sizes.View is null ? cubeSize : sizes.ScaleCubeSetting;
        _half = size * 0.5f;
        _nearest = cubeSize * SideDistance;
        Axes = axes;

        // The rings and the tips of the arrows are here, and a cube among them could not be seen or grabbed.
        var arrow = new GizmoArrow(Vector3.Zero, Vector3.UnitX, sizes.Size, sizes.TranslationCone);
        _tipStart = Math.Min(sizes.Size, arrow.BaseCenter.X) - cubeSize;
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

    /// <summary>Gets half of the size of the flat square that lies on a side in a view where the gizmo keeps its size.</summary>
    /// <param name="side">The side of the handle.</param>
    /// <returns>The lengths along the axes of the box.</returns>
    public Vector3 GetSquare(int side) => GetSquare(side, SquareThickness);

    /// <summary>Tells whether the viewer sees a side from behind, through the box. From inside of the box that is no side, as all of them would be.</summary>
    /// <param name="side">The side.</param>
    /// <returns><see langword="true"/> when the side looks away.</returns>
    public bool IsFar(int side)
    {
        if (_view is not { } view)
            return false;

        Vector3 eye = Axes.ToLocal(view.Eye - _center);
        bool isInside = Math.Abs(eye.X) < _half.X && Math.Abs(eye.Y) < _half.Y && Math.Abs(eye.Z) < _half.Z;

        return !isInside && Vector3.Dot(eye, GetOutward(side)) <= _half[side / 2];
    }

    // Half of the box that the pointer has to hit.
    internal Vector3 GetPickedSize(int side)
        => _view is null ? new Vector3(_cubeSize * 0.5f) : GetSquare(side, 1.0f);

    private Vector3 GetSquare(int side, float thickness)
    {
        float half = GetCubeSize(side) * 0.5f;
        var square = new Vector3(half * SquareWidth);
        square[side / 2] = half * thickness;

        return square;
    }

    // The sides of a large box are at other distances than its middle.
    private float GetCubeSize(int side)
        => _view is { } view ? _cubeSize * view.GetLength(_center + GetHandle(side)) : _cubeSize;

    // Along the axes of the box.
    internal Vector3 GetHandleShift(int side)
    {
        // The cubes of a small box would cover it, and each other.
        float distance = Math.Max(_half[side / 2], _nearest);

        return GetOutward(side) * (distance > _tipStart && distance < _tipEnd ? _tipEnd : distance);
    }
}
