using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Rendering;

/// <summary>
/// Draws the editor's "service" objects - lights, cameras, sinks, sound
/// sources, memos, flyby cameras, sprites, plus placeholders for moveables /
/// statics / imported-geometry instances whose backing asset is missing.
///
/// Markers use textured billboards or solid primitives. Light and flyby guides use lines.
/// </summary>
internal sealed class ServiceObjectRenderer : IDisposable
{
    private readonly IRhiDevice    _device;
    private readonly PipelineHandle _spritePipeline;
    private readonly PipelineHandle _selectedIconPipeline;
    private readonly PipelineHandle _linePipeline;
    private readonly PipelineHandle _markerPipeline;
    // Separate view-params cbuffers for the sprite and line passes. They must
    // NOT share one buffer: on Vulkan UpdateBuffer is an immediate memcpy into
    // mapped memory, so a single buffer written twice per frame would make
    // both draws read the value of the LAST write - collapsing every billboard
    // (the sprite pass would read the line pass' zeroed CamRight/CamUp).
    private readonly BufferHandle   _spriteViewCb;
    private readonly BufferHandle   _lineViewCb;
    private readonly TextureHandle  _iconAtlas;
    private readonly SamplerHandle  _iconSampler;

    private BufferHandle _spriteVb;
    private int          _spriteVbCapacity;
    private byte[] _spriteVbCpu = [];

    private BufferHandle _lineVb;
    private int          _lineVbCapacity;
    private byte[] _lineVbCpu = [];

    private readonly BufferHandle[]        _scratchCbuf = new BufferHandle[1];
    private readonly TextureHandle[]       _scratchTex  = new TextureHandle[1];
    private readonly SamplerHandle[]       _scratchSamp = new SamplerHandle[1];
    private readonly VertexBufferBinding[] _scratchVbs  = new VertexBufferBinding[1];

    // Picking constants exposed to Panel3D so the same hitbox math drives
    // both the renderer's billboards and the ray-cast.
    public const float MarkerHalfExtent = 192.0f;

    // ----- Icon atlas layout -------------------------------------------------
    // 16 icons of 89x89 each, packed in a 4x4 grid. Each cell gets an
    // edge-replicated gutter so bilinear / mip sampling can't bleed pixels
    // from the neighbouring icon.
    private const int IconSize   = 89;
    private const int IconGutter = 8;
    private const int IconCell   = IconSize + IconGutter * 2;  // 105
    private const int AtlasCols  = 4;
    private const int AtlasRows  = 4;
    private const int AtlasW     = IconCell * AtlasCols;       // 420
    private const int AtlasH     = IconCell * AtlasRows;

    // Light volume tessellation. Kept modest - these only appear for the
    // single selected light, so cost is negligible.
    private const int VolumeRingSegments = 24;
    private const int ConeSpokes         = 16;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct SpriteVertex
    {
        public Vector3 CenterWs;  // world-space object centre (same for all 4 verts of one billboard)
        public Vector2 Corner;    //  half-extent in world units along camera right / up
        public Vector2 Uv;
        public uint    Tint;      // RGBA8
    }
    private const int SpriteStride = 12 + 8 + 8 + 4; // 32

    // One service-object icon. Billboards are collected, depth-sorted
    // farthest-first, then emitted so overlapping alpha-blended icons
    // composite in the correct order.
    private readonly record struct Marker(Vector3 Center, ServiceObjectTexture Icon, uint Tint, PositionBasedObjectInstance Instance, float DistanceSquared, bool HasShadow, bool Selected);
    private readonly List<Marker> _markers = new();

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct LineVertex
    {
        public Vector3 Position;
        public uint    Color;     // RGBA8
    }
    private const int LineStride = 16;

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 256)]
    private struct SpriteViewParams
    {
        public Matrix4x4 ViewProjection;   // 64
        public Vector4   CamRightWs;       // 16
        public Vector4   CamUpWs;          // 16
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 256)]
    private struct LineViewParams
    {
        public Matrix4x4 ViewProjection;
    }

    public ServiceObjectRenderer(IRhiDevice device)
    {
        _device = device;

        // ----- Sprite pipeline -----
        var (svs, sps) = ShaderLibrary.Load("ServiceSprite");
        _spritePipeline = CreateIconPipeline(DepthStencilState.DepthReadOnly, "ServiceSpritePipeline");
        _selectedIconPipeline = CreateIconPipeline(DepthStencilState.Disabled, "SelectedServiceSpritePipeline");

        PipelineHandle CreateIconPipeline(DepthStencilState depth, string name) => device.CreatePipeline(new PipelineDesc
        {
            VertexShader   = svs,
            FragmentShader = sps,
            VertexAttributes = new[]
            {
                new VertexAttribute("POSITION", 0, Format.R32G32B32_Float,    bufferSlot: 0, offset: 0),
                new VertexAttribute("TEXCOORD", 0, Format.R32G32_Float,       bufferSlot: 0, offset: 12),
                new VertexAttribute("TEXCOORD", 1, Format.R32G32_Float,       bufferSlot: 0, offset: 20),
                new VertexAttribute("COLOR",    0, Format.R8G8B8A8_UNorm,     bufferSlot: 0, offset: 28),
            },
            VertexBufferLayouts    = new[] { new VertexBufferLayout(strideBytes: SpriteStride) },
            Topology               = PrimitiveTopology.TriangleList,
            Rasterizer             = new RasterizerState(CullMode.None),
            DepthStencil           = depth,
            BlendStates            = new[] { BlendState.AlphaBlend },
            ColorAttachmentFormats = new[] { Format.B8G8R8A8_UNorm },
            DepthAttachmentFormat  = Format.D24_UNorm_S8_UInt,
            DebugName              = name,
        });

        // ----- Line pipeline (reuses the Gizmo shader: Position + Color) -----
        var (lvs, lps) = ShaderLibrary.Load("Gizmo");

        _linePipeline = CreatePipeline(PrimitiveTopology.LineList, "ServiceLinePipeline");
        _markerPipeline = CreatePipeline(PrimitiveTopology.TriangleList, "ServiceMarkerPipeline");

        PipelineHandle CreatePipeline(PrimitiveTopology topology, string name) => device.CreatePipeline(new PipelineDesc
        {
            VertexShader   = lvs,
            FragmentShader = lps,
            VertexAttributes = new[]
            {
                new VertexAttribute("POSITION", 0, Format.R32G32B32_Float, bufferSlot: 0, offset: 0),
                new VertexAttribute("COLOR",    0, Format.R8G8B8A8_UNorm,  bufferSlot: 0, offset: 12),
            },
            VertexBufferLayouts    = new[] { new VertexBufferLayout(strideBytes: LineStride) },
            Topology               = topology,
            Rasterizer             = new RasterizerState(CullMode.None),
            DepthStencil           = DepthStencilState.Default,
            BlendStates            = new[] { BlendState.AlphaBlend },
            ColorAttachmentFormats = new[] { Format.B8G8R8A8_UNorm },
            DepthAttachmentFormat  = Format.D24_UNorm_S8_UInt,
            DebugName              = name,
        });

        _spriteViewCb = device.CreateBuffer(
            new BufferDesc(
                sizeBytes: Unsafe.SizeOf<SpriteViewParams>(),
                usage:     BufferUsage.DynamicUniform,
                bindFlags: BufferBindFlags.Constant,
                debugName: "ServiceSpriteViewParams"),
            ReadOnlySpan<byte>.Empty);
        _lineViewCb = device.CreateBuffer(
            new BufferDesc(
                sizeBytes: Unsafe.SizeOf<LineViewParams>(),
                usage:     BufferUsage.DynamicUniform,
                bindFlags: BufferBindFlags.Constant,
                debugName: "ServiceLineViewParams"),
            ReadOnlySpan<byte>.Empty);

        AllocSpriteVb(8192);
        AllocLineVb(2048);

        // Icon atlas: BGRA8, single mip - CreateTexture takes only mip-0 data
        // here. The per-cell edge-replicated gutter keeps bilinear sampling
        // from bleeding across neighbouring icons.
        var atlasBytes = BuildIconAtlas();
        _iconAtlas = device.CreateTexture(
            new TextureDesc(TextureKind.Texture2D, AtlasW, AtlasH,
                            Format.B8G8R8A8_UNorm, TextureBindFlags.ShaderResource,
                            mipLevels: 1, debugName: "ServiceIconAtlas"),
            atlasBytes);
        // Anisotropic sampling takes several taps even without a mip chain,
        // which softens the minification aliasing on distant billboards.
        _iconSampler = device.CreateSampler(new SamplerDesc(
            FilterMode.Anisotropic, AddressMode.Clamp, maxAnisotropy: 16));
    }

    private static byte[] BuildIconAtlas()
    {
        var bytes = new byte[AtlasW * AtlasH * 4];
        var icons = Enum.GetValues<ServiceObjectTexture>();
        for (int i = 0; i < icons.Length && i < AtlasCols * AtlasRows; i++)
        {
            var img = ViewportTextures.Load(icons[i]);
            if (img.Width != IconSize || img.Height != IconSize) continue;
            byte[] src = img.ToByteArray();

            int col = i % AtlasCols, row = i / AtlasCols;
            int ox = col * IconCell + IconGutter;
            int oy = row * IconCell + IconGutter;

            // Inner icon.
            for (int y = 0; y < IconSize; y++)
                Buffer.BlockCopy(src, y * IconSize * 4, bytes,
                                 ((oy + y) * AtlasW + ox) * 4, IconSize * 4);

            // Top / bottom gutter - replicate the icon's edge rows.
            for (int g = 1; g <= IconGutter; g++)
            {
                Buffer.BlockCopy(bytes, (oy * AtlasW + ox) * 4,
                                 bytes, ((oy - g) * AtlasW + ox) * 4, IconSize * 4);
                Buffer.BlockCopy(bytes, ((oy + IconSize - 1) * AtlasW + ox) * 4,
                                 bytes, ((oy + IconSize - 1 + g) * AtlasW + ox) * 4, IconSize * 4);
            }

            // Left / right gutter (full padded height - fills the corners too).
            for (int y = -IconGutter; y < IconSize + IconGutter; y++)
            {
                int yc       = Math.Clamp(y, 0, IconSize - 1);
                int leftIdx  = ((oy + yc) * AtlasW + ox) * 4;
                int rightIdx = ((oy + yc) * AtlasW + ox + IconSize - 1) * 4;
                int rowBase  = (oy + y) * AtlasW * 4;
                for (int g = 1; g <= IconGutter; g++)
                {
                    Buffer.BlockCopy(bytes, leftIdx,  bytes, rowBase + (ox - g) * 4, 4);
                    Buffer.BlockCopy(bytes, rightIdx, bytes, rowBase + (ox + IconSize - 1 + g) * 4, 4);
                }
            }
        }
        return bytes;
    }

    private void AllocSpriteVb(int vertexCapacity)
    {
        if (_spriteVb.IsValid) _device.Destroy(_spriteVb);
        _spriteVbCapacity = vertexCapacity;
        _spriteVbCpu = new byte[vertexCapacity * SpriteStride];
        _spriteVb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: vertexCapacity * SpriteStride,
                usage:     BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "ServiceSpriteVertices"),
            ReadOnlySpan<byte>.Empty);
    }
    private void AllocLineVb(int vertexCapacity)
    {
        if (_lineVb.IsValid) _device.Destroy(_lineVb);
        _lineVbCapacity = vertexCapacity;
        _lineVbCpu = new byte[vertexCapacity * LineStride];
        _lineVb = _device.CreateBuffer(
            new BufferDesc(
                sizeBytes: vertexCapacity * LineStride,
                usage:     BufferUsage.DynamicVertex,
                bindFlags: BufferBindFlags.Vertex,
                debugName: "ServiceLineVertices"),
            ReadOnlySpan<byte>.Empty);
    }

    /// <summary>Draw the selected icons after the gizmo and before labels in the same frame.</summary>
    public readonly struct SelectionOverlay
    {
        private readonly ServiceObjectRenderer? _owner;
        private readonly int _first;
        private readonly int _count;

        internal SelectionOverlay(ServiceObjectRenderer owner, int first, int count)
        {
            _owner = owner;
            _first = first;
            _count = count;
        }

        public void Draw(ICommandList commands)
        {
            if (_owner is not null && _count > 0)
                _owner.DrawIcons(commands, _owner._selectedIconPipeline, _first, _count);
        }
    }

    public SelectionOverlay Render(ICommandList cl, IReadOnlyList<Room> visibleRooms, Level level,
                        Matrix4x4 viewProjection, Vector3 camPos,
                        HighlightedObjects? highlighted, Vector4 selectionTint,
                        bool showMoveables, bool showStatics, bool showImportedGeometry,
                        bool showLightMeshes, bool useSprites,
                        bool showVolumes, Vector4 volumeColor)
    {
        if (visibleRooms.Count == 0)
            return default;

        var projection = new BillboardProjection(viewProjection);

        // ---- Build sprite + line geometry (resize loop on each VB) ----
        // Collect every billboard, then depth-sort farthest-first so the
        // alpha-blended icons composite correctly where they overlap.
        _markers.Clear();
        int shadows = CollectMarkers(_markers, visibleRooms, level, camPos, highlighted, selectionTint,
                          showMoveables, showStatics, showImportedGeometry,
                          showVolumes, volumeColor);
        int spriteN = 0;
        int selectedVertices = 0;

        if (useSprites)
        {
            _markers.Sort(static (a, b) => a.Selected == b.Selected
                ? b.DistanceSquared.CompareTo(a.DistanceSquared)
                : a.Selected.CompareTo(b.Selected));

            for (int i = _markers.Count - 1; i >= 0 && _markers[i].Selected; i--)
                selectedVertices += _markers[i].HasShadow ? 12 : 6;

            int required = (_markers.Count + shadows) * 6;

            if (required > _spriteVbCapacity)
                AllocSpriteVb(Math.Max(required, _spriteVbCapacity * 2));

            var span = MemoryMarshal.Cast<byte, SpriteVertex>(_spriteVbCpu.AsSpan());

            EmitIcons(projection, span, ref spriteN);
        }

        int lineN;
        int vertexCount;
        for (;;)
        {
            var span = MemoryMarshal.Cast<byte, LineVertex>(_lineVbCpu.AsSpan());
            lineN = BuildLines(span, level, highlighted, showLightMeshes);
            vertexCount = lineN;

            if (!useSprites)
            {
                foreach (var marker in _markers)
                {
                    var transform = marker.Instance.RotationPositionMatrix;

                    foreach (var offset in ServiceMarker.Triangles(marker.Instance is LightInstance))
                        Push(Vector3.Transform(offset, transform), marker.Tint, span, ref vertexCount);
                }
            }

            if (vertexCount <= _lineVbCapacity)
                break;

            AllocLineVb(Math.Max(vertexCount, _lineVbCapacity * 2));
        }

        // ---- Sprite pass ----
        if (spriteN > 0)
        {
            cl.UpdateBuffer(_spriteVb, 0, new ReadOnlySpan<byte>(_spriteVbCpu, 0, spriteN * SpriteStride));

            var vp = new SpriteViewParams
            {
                ViewProjection = viewProjection,
                CamRightWs     = new Vector4(projection.Right, 0.0f),
                CamUpWs        = new Vector4(projection.Up, 0.0f),
            };
            unsafe
            {
                var vpSpan = new ReadOnlySpan<byte>(&vp, sizeof(SpriteViewParams));
                cl.UpdateBuffer(_spriteViewCb, 0, vpSpan);
            }

            if (spriteN > selectedVertices)
                DrawIcons(cl, _spritePipeline, 0, spriteN - selectedVertices);
        }

        // Depth-tested light, sound and camera guides.
        if (vertexCount > 0)
        {
            cl.UpdateBuffer(_lineVb, 0, new ReadOnlySpan<byte>(_lineVbCpu, 0, vertexCount * LineStride));

            var lvp = new LineViewParams { ViewProjection = viewProjection };
            unsafe
            {
                var lvpSpan = new ReadOnlySpan<byte>(&lvp, sizeof(LineViewParams));
                cl.UpdateBuffer(_lineViewCb, 0, lvpSpan);
            }

            cl.SetPipeline(vertexCount > lineN ? _markerPipeline : _linePipeline);
            _scratchCbuf[0] = _lineViewCb;
            cl.SetBindings(new Bindings { ConstantBuffers = _scratchCbuf });
            _scratchVbs[0] = new VertexBufferBinding(_lineVb, 0);
            cl.SetVertexBuffers(_scratchVbs);

            if (vertexCount > lineN)
                cl.Draw(vertexCount - lineN, firstVertex: lineN);

            if (lineN > 0)
            {
                if (vertexCount > lineN)
                    cl.SetPipeline(_linePipeline);

                cl.Draw(lineN);
            }
        }

        return new SelectionOverlay(this, spriteN - selectedVertices, selectedVertices);
    }

    private void DrawIcons(ICommandList cl, PipelineHandle pipeline, int first, int count)
    {
        cl.SetPipeline(pipeline);
        _scratchCbuf[0] = _spriteViewCb;
        _scratchTex[0]  = _iconAtlas;
        _scratchSamp[0] = _iconSampler;
        cl.SetBindings(new Bindings
        {
            ConstantBuffers = _scratchCbuf,
            Textures        = _scratchTex,
            Samplers        = _scratchSamp,
        });
        _scratchVbs[0] = new VertexBufferBinding(_spriteVb, 0);
        cl.SetVertexBuffers(_scratchVbs);
        cl.Draw(count, firstVertex: first);
    }

    public void Dispose()
    {
        if (_spriteVb.IsValid)       _device.Destroy(_spriteVb);
        if (_lineVb.IsValid)         _device.Destroy(_lineVb);
        if (_spriteViewCb.IsValid)   _device.Destroy(_spriteViewCb);
        if (_lineViewCb.IsValid)     _device.Destroy(_lineViewCb);
        if (_iconAtlas.IsValid)      _device.Destroy(_iconAtlas);
        if (_iconSampler.IsValid)    _device.Destroy(_iconSampler);
        if (_selectedIconPipeline.IsValid)
            _device.Destroy(_selectedIconPipeline);

        if (_spritePipeline.IsValid) _device.Destroy(_spritePipeline);
        if (_markerPipeline.IsValid) _device.Destroy(_markerPipeline);
        if (_linePipeline.IsValid)   _device.Destroy(_linePipeline);
    }

    // ======================================================== Sprite build

    private void EmitIcons(in BillboardProjection projection, Span<SpriteVertex> span, ref int spriteN)
    {
        foreach (var marker in _markers)
        {
            const float fadeDistance = 256.0f;
            float fade = marker.DistanceSquared < fadeDistance * fadeDistance
                ? MathF.Sqrt(marker.DistanceSquared) / fadeDistance
                : 1.0f;

            if (marker.HasShadow)
            {
                // The editor offsets the shadow by eight units in the scaled icon rectangle.
                const int iconWidth = (int)(IconSize * 3.5f);
                float scale = 2.0f * Level.SectorSizeUnit / MathF.Max(1.0f, MathF.Sqrt(marker.DistanceSquared));
                var offset = new Vector2(8.0f, -8.0f) * (scale / iconWidth);
                var center = projection.OffsetCenter(marker.Center, offset);
                EmitBillboard(center, marker.Icon, (uint)(255.0f * fade) << 24, span, ref spriteN);
            }

            uint tint = fade < 1.0f ? FadeTint(marker.Tint, fade) : marker.Tint;
            EmitBillboard(marker.Center, marker.Icon, tint, span, ref spriteN);
        }
    }

    private static uint FadeTint(uint tint, float fade)
    {
        var color = new Vector4(tint & 255, (tint >> 8) & 255, (tint >> 16) & 255, tint >> 24);
        return PackRgba(color * (fade / 255.0f));
    }

    private static int CollectMarkers(List<Marker> outList, IReadOnlyList<Room> rooms, Level level, Vector3 camera,
                                          HighlightedObjects? highlighted, Vector4 selectionTint,
                                          bool showMoveables, bool showStatics, bool showImportedGeometry,
                                          bool showVolumes, Vector4 volumeColor)
    {
        int shadows = 0;
        bool supportsShadows = level.Settings.GameVersion == TRVersion.Game.TombEngine;
        uint selRgba = PackRgba(selectionTint);

        foreach (var room in rooms)
        {
            if (room?.Objects == null) continue;
            Vector3 wp = room.WorldPos;
            foreach (var obj in room.Objects)
            {
                if (obj is VolumeInstance && !showVolumes) continue;
                if (obj is not PositionBasedObjectInstance instance ||
                    !TryGetServiceIcon(obj, level, showMoveables, showStatics, showImportedGeometry,
                                       out ServiceObjectTexture icon, out Vector3 position))
                    continue;

                bool sel = highlighted != null && highlighted.Contains(obj);
                uint tint = obj is VolumeInstance vol
                    ? EditorGeometryRenderer.VolumeFillColor(volumeColor, vol.Enabled, sel)
                    : sel ? selRgba : ServiceObjectColor(obj);
                var center = wp + position;
                bool hasShadow = supportsShadows && instance is LightInstance { CanCastDynamicShadows: true };

                if (hasShadow)
                    shadows++;

                outList.Add(new Marker(center, icon, tint, instance, Vector3.DistanceSquared(center, camera), hasShadow, sel));
            }
        }

        return shadows;
    }

    // Per-type sprite tint. Mirrors the legacy DrawPlaceholders / DrawLights /
    // DrawSprites colour table - the icons themselves are mostly white/grey
    // detail so the tint determines the at-a-glance colour code.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint ServiceObjectColor(ObjectInstance obj)
    {
        switch (obj)
        {
            case LightInstance light:
                return light.Type switch
                {
                    LightType.Point   => Rgb(1.0f, 1.0f, 0.25f),
                    LightType.Spot    => Rgb(1.0f, 1.0f, 0.25f),
                    LightType.Effect  => Rgb(1.0f, 1.0f, 0.25f),
                    LightType.FogBulb => Rgb(1.0f, 0.0f, 1.0f),
                    LightType.Shadow  => Rgb(0.5f, 0.5f, 0.5f),
                    LightType.Sun     => Rgb(1.0f, 0.5f, 0.0f),
                    _                 => 0xFF_FF_FF_FFu,
                };

            case CameraInstance:        return Rgb(0.4f, 0.9f, 0.0f);
            case FlybyCameraInstance fb:
                // Per-sequence hue, same scheme as the legacy
                // GetRandomColorByIndex flyby colouring so two flybys of the
                // same sequence share a colour.
                {
                    var c = TombLib.MathC.GetRandomColorByIndex(fb.Sequence, 32, 0.7f);
                    return Rgb(c.X, c.Y, c.Z);
                }
            case SinkInstance:          return Rgb(0.0f, 0.6f, 1.0f);
            case SoundSourceInstance:   return Rgb(1.0f, 0.7f, 0.0f);
            case MemoInstance:          return 0xFF_FF_FF_FFu;
            case SpriteInstance:        return Rgb(1.0f, 0.5f, 0.0f);

            // Missing-asset placeholders: same blueish/violet cue as legacy
            // DrawPlaceholders uses for the unavailable cube.
            case MoveableInstance:      return Rgb(0.4f, 0.4f, 1.0f);
            case StaticInstance:        return Rgb(0.4f, 0.4f, 1.0f);
            case ImportedGeometryInstance: return Rgb(0.5f, 0.3f, 1.0f);

            default:                    return 0xFF_FF_FF_FFu;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint Rgb(float r, float g, float b)
    {
        uint ri = (uint)Math.Clamp((int)(r * 255f + 0.5f), 0, 255);
        uint gi = (uint)Math.Clamp((int)(g * 255f + 0.5f), 0, 255);
        uint bi = (uint)Math.Clamp((int)(b * 255f + 0.5f), 0, 255);
        return ri | (gi << 8) | (bi << 16) | (0xFFu << 24);
    }

    // Determines which icon (if any) should represent this instance, plus
    // its world-space position. Returns false for objects that aren't drawn
    // by the service pass (portals, triggers, ghost block, volumes, plus
    // moveables/statics/imported with a valid asset - those are handled by
    // the ObjectRenderer).
    private static bool TryGetServiceIcon(ObjectInstance obj, Level level,
                                           bool showMoveables, bool showStatics, bool showImportedGeometry,
                                           out ServiceObjectTexture icon, out Vector3 pos)
    {
        switch (obj)
        {
            case LightInstance light:
                icon = light.Type switch
                {
                    LightType.Effect  => ServiceObjectTexture.light_effect,
                    LightType.FogBulb => ServiceObjectTexture.light_fog,
                    LightType.Point   => ServiceObjectTexture.light_point,
                    LightType.Shadow  => ServiceObjectTexture.light_shadow,
                    LightType.Spot    => ServiceObjectTexture.light_spot,
                    LightType.Sun     => ServiceObjectTexture.light_sun,
                    _                 => ServiceObjectTexture.unknown,
                };
                pos = light.Position;
                return true;

            case CameraInstance cam:
                icon = ServiceObjectTexture.camera; pos = cam.Position; return true;
            case FlybyCameraInstance flyby:
                icon = ServiceObjectTexture.flyby_camera; pos = flyby.Position; return true;
            case SinkInstance sink:
                icon = ServiceObjectTexture.sink; pos = sink.Position; return true;
            case SoundSourceInstance snd:
                icon = ServiceObjectTexture.sound_source; pos = snd.Position; return true;
            case MemoInstance memo:
                icon = ServiceObjectTexture.memo; pos = memo.Position; return true;
            // SpriteInstance is drawn by SpriteRenderer (actual TR1/TR2 sprite
            // frame), so the service-object placeholder is skipped here.
            case VolumeInstance volume:
                // Central billboard sprite for box / sphere / prism volumes,
                // tinted at the call site by the volume's state colour.
                icon = ServiceObjectTexture.volume; pos = volume.Position; return true;

            // Missing-asset placeholders - same icons the legacy uses in
            // sprite mode so the user still sees something at the position.
            case MoveableInstance mi when showMoveables:
                if (level.Settings?.WadTryGetMoveable(mi.WadObjectId) == null)
                { icon = ServiceObjectTexture.unknown; pos = mi.Position; return true; }
                break;
            case StaticInstance si when showStatics:
                if (level.Settings?.WadTryGetStatic(si.WadObjectId) == null)
                { icon = ServiceObjectTexture.unknown; pos = si.Position; return true; }
                break;
            case ImportedGeometryInstance ig when showImportedGeometry:
                if (ig.Model?.DirectXModel == null ||
                    ig.Model.DirectXModel.Meshes.Count == 0 || ig.Hidden)
                { icon = ServiceObjectTexture.imp_geo; pos = ig.Position; return true; }
                break;
        }

        icon = ServiceObjectTexture.unknown; pos = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitBillboard(Vector3 centre, ServiceObjectTexture icon, uint tint,
                                       Span<SpriteVertex> v, ref int n)
    {
        if (n + 6 > v.Length) { n += 6; return; }

        int idx = (int)icon;
        int col = idx % AtlasCols, row = idx / AtlasCols;
        float u0 = (col * IconCell + IconGutter)            / (float)AtlasW;
        float v0 = (row * IconCell + IconGutter)            / (float)AtlasH;
        float u1 = (col * IconCell + IconGutter + IconSize) / (float)AtlasW;
        float v1 = (row * IconCell + IconGutter + IconSize) / (float)AtlasH;
        float h  = MarkerHalfExtent;

        // Quad corners in (right, up) coefficients. Up = +Y in the shader's
        // computed basis, so +up = top-of-screen. UV.v=0 is also top of the
        // image, so the +up corner gets v0.
        var p00 = new SpriteVertex { CenterWs = centre, Corner = new Vector2(-h, -h), Uv = new Vector2(u0, v1), Tint = tint };
        var p10 = new SpriteVertex { CenterWs = centre, Corner = new Vector2(+h, -h), Uv = new Vector2(u1, v1), Tint = tint };
        var p11 = new SpriteVertex { CenterWs = centre, Corner = new Vector2(+h, +h), Uv = new Vector2(u1, v0), Tint = tint };
        var p01 = new SpriteVertex { CenterWs = centre, Corner = new Vector2(-h, +h), Uv = new Vector2(u0, v0), Tint = tint };

        v[n++] = p00; v[n++] = p10; v[n++] = p11;
        v[n++] = p00; v[n++] = p11; v[n++] = p01;
    }

    // ======================================================== Line build
    //
    // Inner range = "green", outer = "blue" - same colour convention as the
    // legacy DrawLights / flyby cone routines. Drawn only for the selected
    // light / flyby (cheap and avoids visual clutter from neighbours).

    private const uint LineInner = 0xFF_00_FF_00u; // green
    private const uint LineOuter = 0xFF_FF_00_00u; // blue
    private const uint LineCone  = 0xFF_00_FF_00u; // green for spot inner & sun
    // Light range units: legacy assumes a 1024-diameter base sphere, so
    // OuterRange / InnerRange scale linearly by 1024 to get world units.
    private const float LightRangeToWorld = Level.SectorSizeUnit;

    private int BuildLines(Span<LineVertex> vertices, Level level, HighlightedObjects? highlighted, bool showLightMeshes)
    {
        if (highlighted is null)
            return 0;

        int count = 0;

        foreach (var marker in _markers)
        {
            if (!marker.Selected)
                continue;

            switch (marker.Instance)
            {
                case SoundSourceInstance source when highlighted.SingleSelection == source:
                    int sectors = SoundRange(level, source.SoundId);

                    if (sectors > 0)
                        EmitWireSphere(marker.Center, sectors * Level.SectorSizeUnit, marker.Tint, vertices, ref count);

                    break;

                case LightInstance light when showLightMeshes && highlighted.SingleSelection == light:
                    EmitLightVolume(marker.Center, light, vertices, ref count);
                    break;

                case FlybyCameraInstance flyby:
                    EmitFlybyCone(flyby, vertices, ref count);
                    break;
            }
        }

        return count;
    }

    private static int SoundRange(Level level, int id)
    {
        if (id < 0)
            return 0;

        // Preserve catalog priority without constructing the sorted global sound map every frame.
        foreach (var catalog in level.Settings.SoundCatalogs)
        {
            if (catalog.LoadException is not null || catalog.Sounds is null)
                continue;

            foreach (var sound in catalog.Sounds.SoundInfos)
            {
                if (sound.Id == id)
                    return sound.RangeInSectors;
            }
        }

        return 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitLightVolume(Vector3 centre, LightInstance light,
                                         Span<LineVertex> v, ref int n)
    {
        switch (light.Type)
        {
            case LightType.Point:
            case LightType.Shadow:
            case LightType.FogBulb:
                if (light.Type != LightType.FogBulb && light.InnerRange > 0.0f)
                    EmitWireSphere(centre, light.InnerRange * LightRangeToWorld, LineInner, v, ref n);
                EmitWireSphere(centre, light.OuterRange * LightRangeToWorld, LineOuter, v, ref n);
                break;

            case LightType.Spot:
                float angleScale = (MathF.PI / 180.0f) / MathF.Atan2(0.5f, 1.0f);
                EmitLightCone(light.ObjectMatrix, light.InnerRange, light.InnerAngle * angleScale, LineInner, v, ref n);
                EmitLightCone(light.ObjectMatrix, light.OuterRange, light.OuterAngle * angleScale, LineOuter, v, ref n);
                break;

            case LightType.Sun:
                EmitLightCone(light.ObjectMatrix, 1.0f, 0.01f, LineCone, v, ref n);
                break;
        }
    }

    private static readonly Vector3[] s_lightRim = CreateLightRim();

    private static Vector3[] CreateLightRim()
    {
        var rim = new Vector3[18];

        for (int i = 0; i < rim.Length; i++)
        {
            var (sin, cos) = MathF.SinCos(i * (MathF.Tau / rim.Length));
            rim[i] = new Vector3(sin * 0.5f, cos * 0.5f, 1.0f);
        }

        return rim;
    }

    private static void EmitLightCone(Matrix4x4 model, float range, float width, uint color, Span<LineVertex> vertices, ref int count)
    {
        if (range <= 0.0f || width <= 0.0f)
            return;

        // The editor scales the diameter linearly relative to a cone one sector wide and deep.
        float length = range * LightRangeToWorld;
        float diameter = width * length;
        var transform = Matrix4x4.CreateScale(diameter, diameter, length) * model;
        var previous = Vector3.Transform(s_lightRim[^1], transform);

        foreach (var point in s_lightRim)
        {
            var current = Vector3.Transform(point, transform);
            Push(model.Translation, color, vertices, ref count);
            Push(current, color, vertices, ref count);
            Push(previous, color, vertices, ref count);
            Push(current, color, vertices, ref count);
            previous = current;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitFlybyCone(FlybyCameraInstance flyby, Span<LineVertex> v, ref int n)
    {
        if (flyby.Room == null) return;
        Vector3 centre = flyby.Room.WorldPos + flyby.Position;
        Vector3 fwd    = TransformDir(flyby.ObjectMatrix, Vector3.UnitZ);  // +Z = ObjectMatrix forward
        // FOV is total horizontal field of view in degrees. Convert to a
        // half-angle, and pick a fixed length that's still readable in the
        // viewport (1 sector).
        float halfAngle = flyby.Fov * (float)(Math.PI / 360); // /360 = /2 then deg rad
        if (halfAngle < 0.02f) halfAngle = 0.02f;
        EmitWireCone(centre, fwd, LightRangeToWorld, halfAngle, LineOuter, v, ref n);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static Vector3 TransformDir(Matrix4x4 m, Vector3 d)
    {
        var r = Vector3.TransformNormal(d, m);
        return r.LengthSquared() > 1e-6f ? Vector3.Normalize(r) : -Vector3.UnitZ;
    }

    private static readonly Vector3[] s_sphereEdges = CreateSphereEdges();

    // Emit each edge of the tessellated wireframe once, including the diagonals between rings.
    private static Vector3[] CreateSphereEdges()
    {
        const int LatitudeBands = 6;
        const int Segments = LatitudeBands * 2;
        var edges = new List<Vector3>();

        static Vector3 Point(int band, int segment)
        {
            if (band == 0)
                return -Vector3.UnitY;

            if (band == LatitudeBands)
                return Vector3.UnitY;

            float latitude = MathF.PI * (band / (float)LatitudeBands - 0.5f);
            float longitude = MathF.Tau * (segment % Segments) / Segments;
            float radius = MathF.Cos(latitude);
            return new Vector3(radius * MathF.Sin(longitude), MathF.Sin(latitude), radius * MathF.Cos(longitude));
        }

        for (int band = 0; band < LatitudeBands; band++)
        {
            for (int segment = 0; segment < Segments; segment++)
            {
                var point = Point(band, segment);
                edges.Add(point);
                edges.Add(Point(band + 1, segment));

                if (band == 0)
                    continue;

                edges.Add(point);
                edges.Add(Point(band, segment + 1));

                if (band < LatitudeBands - 1)
                {
                    edges.Add(point);
                    edges.Add(Point(band + 1, segment + 1));
                }
            }
        }

        return edges.ToArray();
    }

    private static void EmitWireSphere(Vector3 centre, float radius, uint color, Span<LineVertex> vertices, ref int count)
    {
        foreach (var point in s_sphereEdges)
            Push(centre + point * radius, color, vertices, ref count);
    }

    // Wire cone: N spokes from the apex to the base + a base circle.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitWireCone(Vector3 apex, Vector3 dir, float length, float halfAngle,
                                      uint color, Span<LineVertex> v, ref int n)
    {
        int needed = ConeSpokes * 2 + VolumeRingSegments * 2;
        if (n + needed > v.Length) { n += needed; return; }

        // Build orthonormal basis around the cone direction.
        Vector3 reference = Math.Abs(dir.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
        Vector3 u = Vector3.Normalize(Vector3.Cross(reference, dir));
        Vector3 w = Vector3.Cross(dir, u);

        float baseRadius = length * (float)Math.Tan(halfAngle);
        Vector3 baseCentre = apex + dir * length;

        // Spokes apex   base ring.
        for (int i = 0; i < ConeSpokes; i++)
        {
            float t = (float)(i * (Math.PI * 2.0) / ConeSpokes);
            Vector3 rim = baseCentre + (u * (float)Math.Cos(t) + w * (float)Math.Sin(t)) * baseRadius;
            Push(apex, color, v, ref n);
            Push(rim,  color, v, ref n);
        }

        // Base circle.
        for (int i = 0; i < VolumeRingSegments; i++)
        {
            float t0 = (float)(i       * (Math.PI * 2.0) / VolumeRingSegments);
            float t1 = (float)((i + 1) * (Math.PI * 2.0) / VolumeRingSegments);
            Vector3 p0 = baseCentre + (u * (float)Math.Cos(t0) + w * (float)Math.Sin(t0)) * baseRadius;
            Vector3 p1 = baseCentre + (u * (float)Math.Cos(t1) + w * (float)Math.Sin(t1)) * baseRadius;
            Push(p0, color, v, ref n);
            Push(p1, color, v, ref n);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void Push(Vector3 p, uint color, Span<LineVertex> v, ref int n)
    {
        int i = n;
        if ((uint)i < (uint)v.Length)
        {
            ref var vert = ref System.Runtime.CompilerServices.Unsafe.Add(
                ref System.Runtime.InteropServices.MemoryMarshal.GetReference(v), i);
            vert.Position = p;
            vert.Color    = color;
        }
        n = i + 1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint PackRgba(Vector4 c)
    {
        uint r = (uint)Math.Clamp((int)(c.X * 255f + 0.5f), 0, 255);
        uint g = (uint)Math.Clamp((int)(c.Y * 255f + 0.5f), 0, 255);
        uint b = (uint)Math.Clamp((int)(c.Z * 255f + 0.5f), 0, 255);
        uint a = (uint)Math.Clamp((int)(c.W * 255f + 0.5f), 0, 255);
        return r | (g << 8) | (b << 16) | (a << 24);
    }
}
