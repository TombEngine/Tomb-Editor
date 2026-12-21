#nullable enable

using System.Drawing;
using System.Numerics;
using TombLib;
using TombLib.Graphics;
using TombLib.Rendering.Preview;

namespace WadTool.Controls;

internal static class WadViewportPicking
{
    // Translate the pick ray to the live gizmo. Drag deltas still use the unmodified ray and current pose.
    public static PickingResultGizmo? PickAtDisplayedPosition(this BaseGizmo gizmo, Ray ray, Vector3 current, Vector3 displayed)
    {
        ray.Position += current - displayed;
        return gizmo.DoPicking(ray);
    }

    // Camera input can arrive before the next draw. Use the live camera only until the first frame.
    public static Ray GetPointerRay(this WadViewportRenderer? viewport, ArcBallCamera camera, Size size,
        float x, float y, out Matrix4x4 viewProjection)
    {
        viewProjection = viewport?.DisplayedViewProjection ?? camera.GetViewProjectionMatrix(size.Width, size.Height);
        return Ray.GetPickRay(new Vector2(x, y), viewProjection, size.Width, size.Height);
    }
}
