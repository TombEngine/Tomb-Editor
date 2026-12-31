using System;
using System.Collections.Generic;
using System.Numerics;
using TombEditor.Extensions;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;

namespace TombEditor.Rendering;

/// <summary>
/// Draws the lines of extensions that have a style (<see cref="MarkLine.Style"/>): as wide at every distance, with a soft edge and the head of an arrow, and never over the gizmo. What hides a part of a line leaves it faint, and the
/// heads are always seen, so a line through walls can be followed too.
/// </summary>
/// <param name="device">The device.</param>
internal sealed class DrawnLineRenderer(IRhiDevice device) : IDisposable
{
    private const float EdgeOpacity = 0.35f;
    private const float FaintOpacity = 0.5f;

    // A line that is darker than this has a light edge.
    private const float DarkLine = 0.28f;

    private readonly TrianglePrimitiveRenderer _throughEverything = new(device, DepthStencilState.Disabled);
    private readonly TrianglePrimitiveRenderer _inTheRooms = new(device, DepthStencilState.DepthReadOnly);

    /// <summary>Draws the lines of a scene over its rooms and objects.</summary>
    /// <param name="commands">The commands of the frame.</param>
    /// <param name="scene">The scene.</param>
    public void Render(ICommandList commands, in RenderScene scene)
    {
        if (scene.MarkLines is not { } marks)
            return;

        var view = new LineView(scene.Camera.GetPosition(), new PixelSize(scene.ViewProjection, scene.ViewportSize.Height), GizmoArea.TryCreate(scene), scene.DisplayScale);

        _throughEverything.Begin();
        _inTheRooms.Begin();

        // The edges come first, so the edge of one line does not cut another line.
        AddLines(marks, scene, view, isEdge: true);
        AddLines(marks, scene, view, isEdge: false);

        _throughEverything.Flush(commands, scene.ViewProjection);
        _inTheRooms.Flush(commands, scene.ViewProjection);
    }

    /// <summary>Releases the buffers.</summary>
    public void Dispose()
    {
        _throughEverything.Dispose();
        _inTheRooms.Dispose();
    }

    private void AddLines(IReadOnlyDictionary<Room, MarkLine[]> marks, in RenderScene scene, in LineView view, bool isEdge)
    {
        IReadOnlyList<Room> rooms = scene.MarkRooms;

        for (int i = 0; i < rooms.Count; i++)
        {
            if (!marks.TryGetValue(rooms[i], out MarkLine[]? lines))
                continue;

            foreach (MarkLine line in lines)
            {
                if (scene.Shows(line) && line.Style is { } style && (style.HasEdge || !isEdge) && line.TryGetEnds(rooms[i], out Vector3 from, out Vector3 to))
                    AddLine(new DrawnLine(from, to, style), line.Color, view, isEdge);
            }
        }
    }

    private void AddLine(in DrawnLine line, Vector4 color, in LineView view, bool isEdge)
    {
        var plain = new Vector3(color.X, color.Y, color.Z);
        var tone = isEdge ? new Vector4(GetEdgeColor(plain), EdgeOpacity) : new Vector4(plain, 1.0f);
        uint full = EditorGeometryRenderer.PackRgba(tone);
        uint faint = EditorGeometryRenderer.PackRgba(tone with { W = tone.W * FaintOpacity });

        bool isSeenThroughWalls = line.Style.IsSeenThroughWalls;
        (LineShape? first, LineShape? last) = LineShape.Create(line, view, isEdge);

        Add(first);
        Add(last);

        void Add(LineShape? shape)
        {
            if (shape is not { } drawn)
                return;

            drawn.AddLine(_inTheRooms, full);

            if (isSeenThroughWalls)
                drawn.AddLine(_throughEverything, faint);

            drawn.AddHead(isSeenThroughWalls ? _throughEverything : _inTheRooms, full);
        }
    }

    private static Vector3 GetEdgeColor(Vector3 color)
        => Vector3.Dot(color, new Vector3(0.299f, 0.587f, 0.114f)) < DarkLine ? Vector3.One : Vector3.Zero;

    /// <summary>A line in the world.</summary>
    /// <param name="From">The start.</param>
    /// <param name="To">The end, which has the head.</param>
    /// <param name="Style">How it is drawn.</param>
    internal readonly record struct DrawnLine(Vector3 From, Vector3 To, LevelLineStyle Style);

    /// <summary>What the shapes of the lines depend on in a frame.</summary>
    /// <param name="Eye">The place of the viewer.</param>
    /// <param name="Pixels">The size of a pixel at a place.</param>
    /// <param name="Gizmo">The area that stays free, or <see langword="null"/>.</param>
    /// <param name="Scale">The number of pixels for one of a screen without scaling.</param>
    internal readonly record struct LineView(Vector3 Eye, PixelSize Pixels, GizmoArea? Gizmo, float Scale);
}
