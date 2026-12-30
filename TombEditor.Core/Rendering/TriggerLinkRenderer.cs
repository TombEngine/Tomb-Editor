using System;
using System.Numerics;
using TombEditor.Triggers;
using TombLib.Graphics;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;

namespace TombEditor.Rendering;

/// <summary>
/// Draws the links of the selected triggers and objects: a thin line with an arrow head at the object. The lines are in the color of the triggers at full brightness with a dark edge, so they read on
/// bright and on dark ground. What hides a part of a line leaves it faint, and the arrow heads are always seen, so a link through walls can be followed too.
/// </summary>
internal sealed class TriggerLinkRenderer(IRhiDevice device) : IDisposable
{
    // The sizes are pixels of a display without scaling.
    private const float LineWidth = 2.0f;
    private const float EdgeWidth = 1.0f;
    private const float HeadLength = 14.0f;
    private const float HeadWidth = 10.0f;

    // The head stops before the middle of the object, where the gizmo and the icons are.
    private const float HeadGap = 6.0f;

    // The head takes at most this part of a link that is short.
    private const float HeadMaxPart = 0.3f;

    // What is nearer to the plane of the viewer than this is not drawn.
    private const float MinDepth = 1.0f;

    private const float EdgeOpacity = 0.75f;
    private const float FaintOpacity = 0.5f;

    private readonly TrianglePrimitiveRenderer _throughEverything = new(device, DepthStencilState.Disabled);
    private readonly TrianglePrimitiveRenderer _inTheRooms = new(device, DepthStencilState.DepthReadOnly);

    /// <summary>Draws the links of a scene over its rooms and objects.</summary>
    /// <param name="commands">The commands of the frame.</param>
    /// <param name="scene">The scene, with the links and the color of the triggers.</param>
    public void Render(ICommandList commands, in RenderScene scene)
    {
        if (scene.TriggerLinks is not { Count: > 0 } links)
            return;

        var pixels = new PixelSize(scene.ViewProjection, scene.ViewportSize.Height);
        Vector3 eye = scene.Camera.GetPosition();
        Vector3 color = Brighten(scene.VolumeColor);

        _throughEverything.Begin();
        _inTheRooms.Begin();

        // The edges come first, so the edge of one line does not cut another line.
        foreach (bool isEdge in (ReadOnlySpan<bool>)[true, false])
        {
            var tone = isEdge ? new Vector4(0.0f, 0.0f, 0.0f, EdgeOpacity) : new Vector4(color, 1.0f);
            uint full = EditorGeometryRenderer.PackRgba(tone);
            uint faint = EditorGeometryRenderer.PackRgba(tone with { W = tone.W * FaintOpacity });

            for (int i = 0; i < links.Count; i++)
            {
                if (LinkShape.TryCreate(links[i], eye, pixels, scene.DisplayScale, isEdge ? EdgeWidth : 0.0f) is not { } shape)
                    continue;

                shape.AddLine(_throughEverything, faint);
                shape.AddLine(_inTheRooms, full);
                shape.AddHead(_throughEverything, full);
            }
        }

        _throughEverything.Flush(commands, scene.ViewProjection);
        _inTheRooms.Flush(commands, scene.ViewProjection);
    }

    public void Dispose()
    {
        _throughEverything.Dispose();
        _inTheRooms.Dispose();
    }

    // The same tone with its largest part at the top, because the themes have dark and gray triggers.
    internal static Vector3 Brighten(Vector4 color)
    {
        float largest = MathF.Max(color.X, MathF.Max(color.Y, color.Z));
        return largest > 0.0f ? new Vector3(color.X, color.Y, color.Z) / largest : Vector3.One;
    }

    // The flat shape of a link, which looks at the viewer.
    private readonly record struct LinkShape(Vector3 Start, Vector3 Base, Vector3 Tip, Vector3 LineAtStart, Vector3 LineAtBase, Vector3 HeadAtBase, bool HasHead)
    {
        // An edge is that many pixels larger on all sides.
        public static LinkShape? TryCreate(TriggerLink link, Vector3 eye, PixelSize pixels, float scale, float edge)
        {
            Vector3 along = link.To - link.From;
            Vector3 across = Vector3.Cross(along, eye - link.From);
            float length = along.Length();

            if (length <= 0.0f || across == Vector3.Zero)
                return null;

            along /= length;
            across = Vector3.Normalize(across);

            float pixel = pixels.At(link.To) * scale;
            float gap = MathF.Min(HeadGap * pixel, length * HeadMaxPart);
            float head = MathF.Min(HeadLength * pixel, length * HeadMaxPart);
            Vector3 tip = link.To - (along * gap);
            Vector3 start = link.From;
            Vector3 headBase = tip - (along * head);
            bool hasHead = pixels.DepthAt(tip) >= MinDepth && pixels.DepthAt(headBase) >= MinDepth;

            if (!ClipToView(ref start, ref headBase, pixels))
                return null;

            float halfLine = ((LineWidth * 0.5f) + edge) * scale;
            float halfHead = (head * (HeadWidth / HeadLength) * 0.5f) + (edge * 2.0f * pixel);

            if (hasHead)
            {
                tip += along * (edge * 2.0f * pixel);
                headBase -= along * (edge * pixel);
            }

            return new LinkShape(start, headBase, tip, across * (halfLine * pixels.At(start)), across * (halfLine * pixels.At(headBase)), across * halfHead, hasHead);
        }

        public void AddLine(TrianglePrimitiveRenderer shapes, uint color)
        {
            shapes.AddTriangle(Start - LineAtStart, Start + LineAtStart, Base + LineAtBase, color, color, color);
            shapes.AddTriangle(Start - LineAtStart, Base + LineAtBase, Base - LineAtBase, color, color, color);
        }

        public void AddHead(TrianglePrimitiveRenderer shapes, uint color)
        {
            if (HasHead)
                shapes.AddTriangle(Base - HeadAtBase, Base + HeadAtBase, Tip, color, color, color);
        }

        // Only the part in front of the viewer has a width.
        private static bool ClipToView(ref Vector3 start, ref Vector3 end, PixelSize pixels)
        {
            float first = pixels.DepthAt(start);
            float last = pixels.DepthAt(end);

            if (first < MinDepth && last < MinDepth)
                return false;

            if (first < MinDepth)
                start = Vector3.Lerp(start, end, (MinDepth - first) / (last - first));
            else if (last < MinDepth)
                end = Vector3.Lerp(start, end, (MinDepth - first) / (last - first));

            return true;
        }
    }
}
