#nullable enable

using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombLib.Graphics;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Preview;

/// <summary>
/// Draws the translate / scale / rotate gizmo as world-space colored
/// geometry, using the RHI. Reads the gizmo state from a
/// <see cref="BaseGizmo"/> snapshot at the start of every <see cref="Render"/>
/// call -- the actual picking + drag math still lives in BaseGizmo, this
/// class only handles the visuals.
///
/// <para>Geometry is rebuilt every frame into a single dynamic vertex
/// buffer. Gizmo geometry is tiny (a few thousand vertices) so the per-frame
/// upload is essentially free.</para>
/// </summary>
public sealed partial class GizmoRenderer : IDisposable
{
    private readonly IRhiDevice    _device;
    private readonly PipelineHandle _pipeline;
    private readonly PipelineHandle _spokePipeline;
    private readonly BufferHandle   _viewCb;

    private BufferHandle _vb;
    private int          _vbCapacity;   // in vertices
    private byte[]       _vbCpu;

    private readonly BufferHandle[]        _scratchCbuf = new BufferHandle[1];
    private readonly VertexBufferBinding[] _scratchVbs  = new VertexBufferBinding[1];

    private const int AxisSegments   = 8;   // tube around translate arrow / scale cylinder
    private const int RingMajor      = 48;  // segments along the rotation torus loop
    private const int RingMinor      = 8;   // segments around the torus tube
    private const int PieSegments    = 64;  // rotation pie helper

    private static readonly Vector2[] s_ringCircle = CreateCircle(RingMajor);
    private static readonly Vector2[] s_tubeCircle = CreateCircle(RingMinor);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct GizmoVertex
    {
        public Vector3 Position;
        public uint    Color;   // RGBA8
    }
    private const int VertexStride = 16;

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 256)]
    private struct ViewParams
    {
        public Matrix4x4 ViewProjection;
    }

    public GizmoRenderer(IRhiDevice device)
    {
        _device = device;

        var (vs, ps) = ShaderLibrary.Load("Gizmo");
        PipelineHandle CreatePipeline(PrimitiveTopology topology, string name) => device.CreatePipeline(new PipelineDesc
        {
            VertexShader   = vs,
            FragmentShader = ps,
            VertexAttributes = new[]
            {
                new VertexAttribute("POSITION", 0, Format.R32G32B32_Float, bufferSlot: 0, offset: 0),
                new VertexAttribute("COLOR",    0, Format.R8G8B8A8_UNorm,  bufferSlot: 0, offset: 12),
            },
            VertexBufferLayouts    = new[] { new VertexBufferLayout(strideBytes: VertexStride) },
            Topology               = topology,
            Rasterizer             = new RasterizerState(CullMode.None),
            DepthStencil           = DepthStencilState.Default,
            // Alpha-blend so the rotation pie (drawn at ~0.58 alpha) shows
            // through; opaque axes use alpha=255 and behave identically.
            BlendStates            = new[] { BlendState.AlphaBlend },
            ColorAttachmentFormats = [Format.B8G8R8A8_UNorm],
            DepthAttachmentFormat  = Format.D24_UNorm_S8_UInt,
            DebugName              = name,
        });

        _pipeline = CreatePipeline(PrimitiveTopology.TriangleList, "GizmoPipeline");
        _spokePipeline = CreatePipeline(PrimitiveTopology.LineList, "GizmoSpoke");

        _viewCb = device.CreateBuffer(
            new BufferDesc(
                sizeBytes: Unsafe.SizeOf<ViewParams>(),
                usage:     BufferUsage.DynamicUniform,
                bindFlags: BufferBindFlags.Constant,
                debugName: "GizmoViewParams"),
            ReadOnlySpan<byte>.Empty);

        AllocateVb(8192);
    }

    private void AllocateVb(int vertexCapacity)
    {
        if (_vb.IsValid) _device.Destroy(_vb);
        _vbCapacity = vertexCapacity;
        _vbCpu = new byte[vertexCapacity * VertexStride];
        _vb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: vertexCapacity * VertexStride,
                usage:     BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "GizmoVertices"),
            ReadOnlySpan<byte>.Empty);
    }

    public void Render(ICommandList cl, in BaseGizmo.PublicState s, Matrix4x4 viewProjection)
    {
        if (!s.DrawGizmo)
            return;

        // Stage 1 -- build geometry into _vbCpu.
        var span = MemoryMarshal.Cast<byte, GizmoVertex>(_vbCpu.AsSpan());
        int n = 0;
        int faintVertices = Build(s, span, ref n);
        if (n == 0)
            return;
        if (n > _vbCapacity)
        {
            // Resize then re-emit. We only get here once per (gizmo-config,
            // first-frame) pair -- subsequent frames hit the same capacity.
            AllocateVb(Math.Max(n, _vbCapacity * 2));
            span = MemoryMarshal.Cast<byte, GizmoVertex>(_vbCpu.AsSpan());
            n = 0;
            faintVertices = Build(s, span, ref n);
        }

        // Stage 2 -- upload + bind + draw.
        cl.UpdateBuffer(_vb, 0, new ReadOnlySpan<byte>(_vbCpu, 0, n * VertexStride));

        var vp = new ViewParams { ViewProjection = viewProjection };
        unsafe
        {
            var vpSpan = new ReadOnlySpan<byte>(&vp, sizeof(ViewParams));
            cl.UpdateBuffer(_viewCb, 0, vpSpan);
        }

        cl.ClearDepth();
        cl.SetPipeline(_pipeline);
        _scratchCbuf[0] = _viewCb;
        cl.SetBindings(new Bindings { ConstantBuffers = _scratchCbuf });
        _scratchVbs[0] = new VertexBufferBinding(_vb, 0);
        cl.SetVertexBuffers(_scratchVbs);
        bool rotating = s.ActiveMode is GizmoMode.RotateX or GizmoMode.RotateY or GizmoMode.RotateZ;
        int triangleVertices = rotating ? n - 2 : n;

        // The faint handles are below the others, wherever they are.
        if (faintVertices > 0)
        {
            cl.Draw(faintVertices);
            cl.ClearDepth();
        }

        cl.Draw(triangleVertices - faintVertices, firstVertex: faintVertices);

        if (rotating)
        {
            cl.SetPipeline(_spokePipeline);
            cl.SetBindings(new Bindings { ConstantBuffers = _scratchCbuf });
            cl.SetVertexBuffers(_scratchVbs);
            cl.Draw(2, firstVertex: triangleVertices);
        }
    }

    public void Dispose()
    {
        if (_vb.IsValid)        _device.Destroy(_vb);
        if (_viewCb.IsValid)    _device.Destroy(_viewCb);
        if (_pipeline.IsValid)  _device.Destroy(_pipeline);
        if (_spokePipeline.IsValid) _device.Destroy(_spokePipeline);
    }

    // =========================================================== Geometry

    // Colour palette: axis colour, plus a brighter version when active or
    // hovered. Last byte = A (255 = opaque).
    private const uint Cx = 0xFF_00_00_FFu; // R
    private const uint Cy = 0xFF_00_FF_00u; // G
    private const uint Cz = 0xFF_FF_00_00u; // B
    private const uint CxHi = 0xFF_99_99_FFu;
    private const uint CyHi = 0xFF_99_FF_99u;
    private const uint CzHi = 0xFF_FF_99_99u;

    // Pie colour: same axis hue, alpha ~0.58 (legacy _rotationAlpha).
    private const uint PieX = 0x94_00_00_FFu;
    private const uint PieY = 0x94_00_FF_00u;
    private const uint PieZ = 0x94_FF_00_00u;

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint AxisColor(GizmoMode self, in BaseGizmo.PublicState s, uint normal, uint hi)
        => (s.ActiveMode == self || (s.ActiveMode == GizmoMode.None && s.HoveredMode == self)) ? hi : normal;

    // Returns the number of vertices that are drawn first and below the rest.
    private static int Build(in BaseGizmo.PublicState s, Span<GizmoVertex> v, ref int n)
    {
        if (s.View is { } view)
            return BuildScreenGeometry(s, view.Eye, v, ref n);

        BuildGeometry(s, v, ref n);
        return 0;
    }

    private static void BuildGeometry(in BaseGizmo.PublicState s, Span<GizmoVertex> v, ref int n)
    {
        float size = s.Orientation == GizmoOrientation.UpsideDown ? -s.Size : s.Size;
        float axisR = s.LineThickness * 0.5f;
        float scaleAxis = size * 0.5f;
        float scaleR = axisR * 1.1f;

        // --- Rotation rings ------------------------------------------------
        // The legacy renderer pins the ring while a rotate drag is active
        // (uses the frozen matrix); we mirror that.
        if (s.SupportRotationY)
        {
            var m = s.ActiveMode == GizmoMode.RotateY ? s.FrozenRotateMatrixY : s.RotateMatrixY;
            // Around Y -> loop in XZ plane.
            EmitRing(s.Position, axis: Vector3.UnitY, perpA: Vector3.UnitX, perpB: Vector3.UnitZ,
                     m, s.Size, axisR, AxisColor(GizmoMode.RotateY, s, Cy, CyHi), v, ref n);
        }
        if (s.SupportRotationX)
        {
            var m = s.ActiveMode == GizmoMode.RotateX ? s.FrozenRotateMatrixX : s.RotateMatrixX;
            // Around X -> loop in YZ plane.
            EmitRing(s.Position, axis: Vector3.UnitX, perpA: Vector3.UnitY, perpB: Vector3.UnitZ,
                     m, s.Size, axisR, AxisColor(GizmoMode.RotateX, s, Cx, CxHi), v, ref n);
        }
        if (s.SupportRotationZ)
        {
            var m = s.ActiveMode == GizmoMode.RotateZ ? s.FrozenRotateMatrixZ : s.RotateMatrixZ;
            // Around Z -> loop in XY plane.
            EmitRing(s.Position, axis: Vector3.UnitZ, perpA: Vector3.UnitX, perpB: Vector3.UnitY,
                     m, s.Size, axisR, AxisColor(GizmoMode.RotateZ, s, Cz, CzHi), v, ref n);
        }

        // --- Scale handles -------------------------------------------------
        // Cylinder + cube halfway down each axis. Picking math treats the
        // cube as the actual handle, the cylinder is just the visual stem.
        if (s.SupportScale)
        {
            var axes = s.ScaleAxes;

            EmitScaleHandle(s, axes.X * scaleAxis, axes.Y, axes.Z, scaleR, AxisColor(GizmoMode.ScaleX, s, Cx, CxHi), v, ref n);
            EmitScaleHandle(s, axes.Y * scaleAxis, axes.X, axes.Z, scaleR, AxisColor(GizmoMode.ScaleY, s, Cy, CyHi), v, ref n);

            // Z scale shifts in -Z to match the picking.
            EmitScaleHandle(s, -axes.Z * scaleAxis, axes.X, axes.Y, scaleR, AxisColor(GizmoMode.ScaleZ, s, Cz, CzHi), v, ref n);
        }

        // --- Handles of a box ----------------------------------------------
        if (s.Box is { } box)
        {
            for (int side = 0; side < GizmoBox.HandleCount; side++)
            {
                int axis = side / 2;
                (uint normal, uint hi) = axis switch { 0 => (Cx, CxHi), 1 => (Cy, CyHi), _ => (Cz, CzHi) };
                uint color = AxisColor(GizmoBox.GetMode(side), s, normal, hi);
                Vector3 anchor = box.GetAnchor(side);
                Vector3 handle = box.GetHandle(side);

                // A handle that stands off its side is tied to it.
                if (handle.LengthSquared() > anchor.LengthSquared() * 1.0001f)
                {
                    EmitTube(s.Position + anchor, s.Position + handle, box.Axes[(axis + 1) % 3], box.Axes[(axis + 2) % 3],
                             axisR * 0.5f, AxisSegments, color, v, ref n);
                }

                EmitCube(s.Position + handle, box.Axes, s.ScaleCubeSize * 0.5f, color, v, ref n);
            }
        }

        // --- Translate arrows ---------------------------------------------
        if (s.SupportTranslateX)
            EmitAxisAndCone(s.Position, s.ArrowAxes.X, size, axisR, s.TranslationConeSize,
                            AxisColor(GizmoMode.TranslateX, s, Cx, CxHi), v, ref n);
        if (s.SupportTranslateY)
            EmitAxisAndCone(s.Position, s.ArrowAxes.Y, size, axisR, s.TranslationConeSize,
                            AxisColor(GizmoMode.TranslateY, s, Cy, CyHi), v, ref n);
        if (s.SupportTranslateZ)
            // TR Z axis points -Z in pick math (Position - UnitZ * arrowShift).
            EmitAxisAndCone(s.Position, -s.ArrowAxes.Z, size, axisR, s.TranslationConeSize,
                            AxisColor(GizmoMode.TranslateZ, s, Cz, CzHi), v, ref n);

        EmitRotationPies(s, v, ref n);
    }

    // The rotation pie helper, only while a rotate handle is dragged.
    private static void EmitRotationPies(in BaseGizmo.PublicState s, Span<GizmoVertex> v, ref int n)
    {
        switch (s.ActiveMode)
        {
            case GizmoMode.RotateY:
                EmitRotationPie(s, Vector3.UnitX, Vector3.UnitZ,
                                s.FrozenRotateMatrixY,
                                s.RotationPickAngle, s.RotationLastMouseAngle, PieY, v, ref n);
                break;
            case GizmoMode.RotateX:
                // Legacy: startAngle = -pi/2 - rotationPickAngle, around X (loop in YZ).
                EmitRotationPie(s, Vector3.UnitY, Vector3.UnitZ,
                                s.FrozenRotateMatrixX,
                                -(float)Math.PI * 0.5f - s.RotationPickAngle,
                                -(float)Math.PI * 0.5f - s.RotationLastMouseAngle, PieX, v, ref n);
                break;
            case GizmoMode.RotateZ:
                // The XZ sector rotated by +90 degrees about X maps local Z to -Y.
                EmitRotationPie(s, Vector3.UnitX, -Vector3.UnitY,
                                s.FrozenRotateMatrixZ,
                                (float)Math.PI + s.RotationPickAngle,
                                (float)Math.PI + s.RotationLastMouseAngle, PieZ, v, ref n);
                break;
        }
    }

    // ------------- Geometry primitives ------------------------------------

    // Scale handle: cylinder stem + cube, both along the axes of the handles.
    private static void EmitScaleHandle(in BaseGizmo.PublicState s, Vector3 shift, Vector3 u, Vector3 w, float radius, uint color, Span<GizmoVertex> v, ref int n)
    {
        EmitTube(s.Position, s.Position + shift, u, w, radius, AxisSegments, color, v, ref n);
        EmitCube(s.Position + shift, s.ScaleAxes, s.ScaleCubeSize * 0.5f, color, v, ref n);
    }

    // Translate arrow: cylinder shaft + cone cap.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitAxisAndCone(Vector3 origin, Vector3 dir,
                                         float size, float axisRadius, float coneDiameter,
                                         uint color,
                                         Span<GizmoVertex> v, ref int n)
    {
        var arrow = new GizmoArrow(origin, dir, size, coneDiameter);
        EmitTube(origin, arrow.ShaftEnd, arrow.Right, arrow.Up, axisRadius, AxisSegments, color, v, ref n);
        var previous = arrow.RimPoint(0);

        for (int i = 1; i <= GizmoArrow.Segments; i++)
        {
            var next = arrow.RimPoint(i);
            Push(previous, color, v, ref n);
            Push(next, color, v, ref n);
            Push(arrow.Apex, color, v, ref n);
            Push(arrow.BaseCenter, color, v, ref n);
            Push(next, color, v, ref n);
            Push(previous, color, v, ref n);
            previous = next;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitTube(Vector3 a, Vector3 b, Vector3 u, Vector3 w,
                                  float radius, int segments, uint color,
                                  Span<GizmoVertex> v, ref int n)
    {
        for (int i = 0; i < segments; i++)
        {
            float a0 = (float)(i       * (Math.PI * 2.0) / segments);
            float a1 = (float)((i + 1) * (Math.PI * 2.0) / segments);
            Vector3 off0 = (u * (float)Math.Cos(a0) + w * (float)Math.Sin(a0)) * radius;
            Vector3 off1 = (u * (float)Math.Cos(a1) + w * (float)Math.Sin(a1)) * radius;

            Push(a + off0, color, v, ref n);
            Push(a + off1, color, v, ref n);
            Push(b + off0, color, v, ref n);
            Push(b + off0, color, v, ref n);
            Push(a + off1, color, v, ref n);
            Push(b + off1, color, v, ref n);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitCube(Vector3 centre, in GizmoAxes axes, float halfExtent, uint color,
                                  Span<GizmoVertex> v, ref int n)
    {
        float h = halfExtent;
        Vector3 c000 = centre + axes.ToWorld(new Vector3(-h, -h, -h));
        Vector3 c100 = centre + axes.ToWorld(new Vector3(+h, -h, -h));
        Vector3 c010 = centre + axes.ToWorld(new Vector3(-h, +h, -h));
        Vector3 c110 = centre + axes.ToWorld(new Vector3(+h, +h, -h));
        Vector3 c001 = centre + axes.ToWorld(new Vector3(-h, -h, +h));
        Vector3 c101 = centre + axes.ToWorld(new Vector3(+h, -h, +h));
        Vector3 c011 = centre + axes.ToWorld(new Vector3(-h, +h, +h));
        Vector3 c111 = centre + axes.ToWorld(new Vector3(+h, +h, +h));

        // 6 faces x 2 tris. CullMode.None so winding is irrelevant.
        EmitQuad(c000, c010, c110, c100, color, v, ref n); // -Z
        EmitQuad(c001, c101, c111, c011, color, v, ref n); // +Z
        EmitQuad(c000, c100, c101, c001, color, v, ref n); // -Y
        EmitQuad(c010, c011, c111, c110, color, v, ref n); // +Y
        EmitQuad(c000, c001, c011, c010, color, v, ref n); // -X
        EmitQuad(c100, c110, c111, c101, color, v, ref n); // +X
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                                  uint color, Span<GizmoVertex> v, ref int n)
    {
        Push(a, color, v, ref n); Push(b, color, v, ref n); Push(c, color, v, ref n);
        Push(a, color, v, ref n); Push(c, color, v, ref n); Push(d, color, v, ref n);
    }

    // Torus ring around <axis>, of major radius <ringR> and tube radius
    // <tubeR>. The ring lies in the plane spanned by (perpA, perpB) in local
    // space, then is transformed by <rot> and translated by <origin>.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitRing(Vector3 origin, Vector3 axis, Vector3 perpA, Vector3 perpB,
                                  Matrix4x4 rot, float ringR, float tubeR, uint color,
                                  Span<GizmoVertex> v, ref int n)
    {
        // Pre-transform the basis vectors.
        Vector3 ax = Vector3.TransformNormal(axis,  rot);
        Vector3 pa = Vector3.TransformNormal(perpA, rot);
        Vector3 pb = Vector3.TransformNormal(perpB, rot);

        Span<Vector3> previous = stackalloc Vector3[RingMinor + 1];
        Span<Vector3> current = stackalloc Vector3[RingMinor + 1];

        for (int i = 0; i <= RingMajor; i++)
        {
            Vector2 direction = s_ringCircle[i];
            Vector3 radial = pa * direction.X + pb * direction.Y;
            Vector3 center = origin + radial * ringR;

            for (int j = 0; j <= RingMinor; j++)
            {
                Vector2 sample = s_tubeCircle[j];
                current[j] = center + (radial * sample.X + ax * sample.Y) * tubeR;
            }

            if (i > 0)
            {
                for (int j = 0; j < RingMinor; j++)
                {
                    Push(previous[j], color, v, ref n);
                    Push(previous[j + 1], color, v, ref n);
                    Push(current[j], color, v, ref n);
                    Push(current[j], color, v, ref n);
                    Push(previous[j + 1], color, v, ref n);
                    Push(current[j + 1], color, v, ref n);
                }
            }

            var swap = previous;
            previous = current;
            current = swap;
        }
    }

    private static Vector2[] CreateCircle(int segments)
    {
        var samples = new Vector2[segments + 1];

        for (int i = 0; i <= segments; i++)
        {
            float angle = (float)(i * Math.Tau / segments);
            samples[i] = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
        }

        return samples;
    }

    // Filled angular sector (the legacy "rotation helper geometry") + a thin
    // radial line to the cursor. Generated in the same local frame as the
    // matching ring so it sits flat on top of it.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitRotationPie(in BaseGizmo.PublicState s,
                                         Vector3 perpALocal, Vector3 perpBLocal,
                                         Matrix4x4 frozenRot,
                                         float startAngle, float endAngle, uint color,
                                         Span<GizmoVertex> v, ref int n)
    {
        // Take the shorter arc (so a quick wrap-around doesn't fill 350 deg
        // instead of 10 deg) and order start < end.
        float mouseAngle = endAngle;
        float shortest = endAngle - startAngle;
        shortest = (float)(shortest - Math.Round(shortest / (Math.PI * 2)) * (Math.PI * 2));
        endAngle = startAngle + shortest;
        if (startAngle > endAngle) (startAngle, endAngle) = (endAngle, startAngle);

        Vector3 pa = Vector3.TransformNormal(perpALocal, frozenRot);
        Vector3 pb = Vector3.TransformNormal(perpBLocal, frozenRot);

        float step = (endAngle - startAngle) / PieSegments;
        Vector3 prev = s.Position + (pa * (float)Math.Cos(startAngle) + pb * (float)-Math.Sin(startAngle)) * s.Size;
        for (int i = 0; i < PieSegments; i++)
        {
            float ang = startAngle + (i + 1) * step;
            Vector3 cur = s.Position + (pa * (float)Math.Cos(ang) + pb * (float)-Math.Sin(ang)) * s.Size;

            Push(s.Position, color, v, ref n);
            Push(prev,       color, v, ref n);
            Push(cur,        color, v, ref n);
            prev = cur;
        }

        // Append a line after the triangles so the spoke stays one pixel wide at any zoom.
        Vector3 spokeDir = pa * (float)Math.Cos(mouseAngle) + pb * (float)-Math.Sin(mouseAngle);
        const uint spokeColor = 0xFF_FF_FF_FFu;
        Push(s.Position, spokeColor, v, ref n);
        Push(s.Position + spokeDir * s.RotationLastMouseRadius, spokeColor, v, ref n);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void Push(Vector3 p, uint color, Span<GizmoVertex> v, ref int n)
    {
        // What does not fit is counted all the same, so that Render() makes the buffer larger.
        int i = n++;
        if ((uint)i >= (uint)v.Length) return;
        ref var vert = ref System.Runtime.CompilerServices.Unsafe.Add(
            ref System.Runtime.InteropServices.MemoryMarshal.GetReference(v), i);
        vert.Position = p;
        vert.Color    = color;
    }
}
