#nullable enable

using System.Numerics;

namespace TombLib.Graphics;

/// <summary>What a drag of a gizmo changed since the handle was pressed.</summary>
/// <param name="Mode">The handle.</param>
/// <param name="Amount">The distance along the axis of an arrow, the degrees of a ring from -180 to 180, or the factor of a scale handle. It is 0 for a handle of a box, whose size tells the change.</param>
public readonly record struct GizmoDrag(GizmoMode Mode, float Amount)
{
    /// <summary>Gets a value indicating whether an arrow is dragged.</summary>
    public bool IsMove => Mode is GizmoMode.TranslateX or GizmoMode.TranslateY or GizmoMode.TranslateZ;

    /// <summary>Gets a value indicating whether a ring is dragged.</summary>
    public bool IsTurn => Mode is GizmoMode.RotateX or GizmoMode.RotateY or GizmoMode.RotateZ;

    /// <summary>Gets a value indicating whether a scale handle is dragged.</summary>
    public bool IsScale => Mode is GizmoMode.ScaleX or GizmoMode.ScaleY or GizmoMode.ScaleZ;

    /// <summary>Gets a value indicating whether a side or a corner of a box is dragged.</summary>
    public bool IsResize => Mode is >= GizmoMode.FirstBoxHandle and <= GizmoMode.LastBoxHandle;

    /// <summary>Gets the lengths of the box that the handle changes, as <see cref="GizmoBox.GetOutward"/> tells them.</summary>
    public Vector3 Outward => IsResize ? GizmoBox.GetOutward(Mode - GizmoMode.FirstBoxHandle) : Vector3.Zero;

    /// <summary>Gets the index of the axis of an arrow, a ring or a scale handle: 0 for X, 1 for Y and 2 for Z.</summary>
    public int Axis => Mode switch
    {
        GizmoMode.TranslateX or GizmoMode.RotateX or GizmoMode.ScaleX => 0,
        GizmoMode.TranslateY or GizmoMode.RotateY or GizmoMode.ScaleY => 1,
        _ => 2
    };
}
