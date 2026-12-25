#nullable enable

using System.Numerics;
using TombLib;
using TombLib.Graphics;

namespace WadTool.Tests.Infrastructure;

/// <summary>Drags the handles of a gizmo as the pointer does.</summary>
internal static class GizmoPointer
{
    /// <summary>Presses a handle from the side, moves the pointer and releases it.</summary>
    /// <param name="gizmo">The gizmo.</param>
    /// <param name="handle">An arrow or a scale handle.</param>
    /// <param name="direction">The direction from the target to the handle, of length one.</param>
    /// <param name="distance">How far the pointer moves along the direction.</param>
    /// <param name="during">What to do before the release.</param>
    public static void Drag(BaseGizmo gizmo, GizmoMode handle, Vector3 direction, float distance, Action? during = null)
    {
        var side = Vector3.Normalize(Vector3.Cross(direction, MathF.Abs(direction.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
        var center = gizmo.GetPublicState().Position;

        for (float place = 1.0f; place < 4096.0f; place += 4.0f)
        {
            var point = center + (direction * place);

            if (!TryPress(gizmo, handle, new Ray(point + (side * 5000.0f), -side)))
                continue;

            var view = Matrix4x4.CreateLookAt(point + (side * 5000.0f), point, direction);
            Move(gizmo, view, new Ray(point + (side * 5000.0f) + (direction * distance), -side), during);
            return;
        }

        Assert.Fail("The handle " + handle + " is not where it was looked for.");
    }

    /// <summary>Presses the ring around the Y axis from above, turns the pointer around the target and releases it.</summary>
    /// <param name="gizmo">The gizmo.</param>
    /// <param name="degrees">How far the pointer goes around the target.</param>
    /// <param name="during">What to do before the release.</param>
    public static void TurnAroundY(BaseGizmo gizmo, float degrees, Action? during = null)
    {
        Assert.IsTrue(TryPress(gizmo, GizmoMode.RotateY, FromAbove(40.0f)));
        Move(gizmo, Matrix4x4.Identity, FromAbove(40.0f + degrees), during);

        Ray FromAbove(float angle)
        {
            var state = gizmo.GetPublicState();
            var (sin, cos) = MathF.SinCos(angle * MathF.PI / 180.0f);

            return new Ray(state.Position + (new Vector3(cos, 0.0f, -sin) * state.Size) + (Vector3.UnitY * 5000.0f), -Vector3.UnitY);
        }
    }

    private static bool TryPress(BaseGizmo gizmo, GizmoMode handle, Ray ray)
    {
        if (gizmo.DoPicking(ray) is not { } picked)
            return false;

        gizmo.ActivateGizmo(picked);

        if (gizmo.GetPublicState().ActiveMode == handle)
            return true;

        _ = gizmo.MouseUp();
        return false;
    }

    private static void Move(BaseGizmo gizmo, Matrix4x4 view, Ray ray, Action? during)
    {
        _ = gizmo.MouseMoved(view, ray);
        during?.Invoke();
        _ = gizmo.MouseUp();
    }
}
