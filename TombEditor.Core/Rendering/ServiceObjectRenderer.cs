using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Rendering;

/// <summary>
/// Draws the editor's "service" objects - lights, cameras, sinks, sound
/// sources, memos, flyby cameras, sprites, plus placeholders for moveables /
/// statics / imported-geometry instances whose backing asset is missing.
///
/// Markers use textured billboards or solid primitives. Light guides use lines.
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
    private readonly SamplerHandle _iconSampler;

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
    private readonly record struct Marker(Vector3 Center, ServiceObjectTexture Icon, uint Tint, PositionBasedObjectInstance? Instance, float Distance, float Depth, int Order, bool HasShadow, bool Selected);
    private readonly List<Marker> _markers = new();
    private readonly Frustum _solidFrustum = new();
    private float _selectedVolumeIconSize;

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

        _iconAtlas = ServiceIconAtlas.Shared.Upload(device);
        _iconSampler = device.CreateSampler(new SamplerDesc(
            FilterMode.Anisotropic, AddressMode.Clamp, maxAnisotropy: 16));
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

    /// <summary>Draws the selected icons in the same frame: the small ones of volumes below the gizmo, the others after it and before the labels.</summary>
    public readonly struct SelectionOverlay
    {
        private readonly ServiceObjectRenderer? _owner;
        private readonly int _first;
        private readonly int _smallCount;
        private readonly int _count;

        internal SelectionOverlay(ServiceObjectRenderer owner, int first, int smallCount, int count)
        {
            _owner = owner;
            _first = first;
            _smallCount = smallCount;
            _count = count;
        }

        public void DrawBelowGizmo(ICommandList commands)
            => Draw(commands, _first, _smallCount);

        public void Draw(ICommandList commands)
            => Draw(commands, _first + _smallCount, _count - _smallCount);

        private void Draw(ICommandList commands, int first, int count)
        {
            if (_owner is not null && count > 0)
                _owner.DrawIcons(commands, _owner._selectedIconPipeline, first, count);
        }
    }

    public SelectionOverlay Render(ICommandList cl, ReadOnlySpan<Room> visibleRooms, Level level,
                        Matrix4x4 viewProjection, Vector3 camPos,
                        HighlightedObjects? highlighted, Vector4 selectionTint,
                        bool showMoveables, bool showStatics, bool showImportedGeometry,
                        bool showLightMeshes, bool useSprites,
                        bool showVolumes, Vector4 volumeColor, bool showOtherObjects = true,
                        SpriteRenderer? gameSprites = null, ReadOnlySpan<GhostBlockInstance> ghosts = default, Vector4 ghostColor = default, int viewportHeight = 480, int selectedFlybySequence = -1, TextureAtlas? atlas = null,
                        float selectedVolumeIconSize = 0.0f)
    {
        if (visibleRooms.IsEmpty)
            return default;

        var projection = new BillboardProjection(viewProjection);

        // ---- Build sprite + line geometry (resize loop on each VB) ----
        // Collect visible billboards, then depth-sort farthest-first so the
        // alpha-blended icons composite correctly where they overlap.
        _markers.Clear();
        int shadows = CollectMarkers(_markers, visibleRooms, level, camPos, viewProjection, projection, useSprites, highlighted, selectionTint,
                          showMoveables, showStatics, showImportedGeometry,
                          showVolumes, volumeColor, showOtherObjects, ghosts, ghostColor, selectedFlybySequence, atlas, out var selectedMarker);
        int spriteN = 0;
        int selectedVertices = 0;
        int smallVertices = 0;
        _selectedVolumeIconSize = selectedVolumeIconSize;

        if (useSprites)
        {
            SortIcons();

            for (int i = _markers.Count - 1; i >= 0 && _markers[i].Selected; i--)
            {
                int vertices = _markers[i].HasShadow ? 12 : 6;
                selectedVertices += vertices;

                if (IsSmall(_markers[i]))
                    smallVertices += vertices;
            }

            int required = (_markers.Count + shadows) * 6;

            if (required > _spriteVbCapacity)
                AllocSpriteVb(Math.Max(required, _spriteVbCapacity * 2));

            var span = MemoryMarshal.Cast<byte, SpriteVertex>(_spriteVbCpu.AsSpan());

            EmitIcons(projection, span, ref spriteN, viewportHeight);
        }
        else
        {
            _solidFrustum.Update(viewProjection);
        }

        int lineN;
        int vertexCount;
        for (;;)
        {
            var span = MemoryMarshal.Cast<byte, LineVertex>(_lineVbCpu.AsSpan());
            lineN = BuildRangeLines(span, level, selectedMarker, showLightMeshes);
            vertexCount = lineN;

            if (!useSprites)
            {
                foreach (ref readonly var marker in CollectionsMarshal.AsSpan(_markers))
                {
                    var transform = marker.Instance?.RotationPositionMatrix ?? Matrix4x4.CreateTranslation(marker.Center);

                    bool light = marker.Instance is LightInstance;

                    if (!_solidFrustum.Contains(ServiceMarker.Bounds(transform.Translation, light)))
                        continue;

                    var triangles = ServiceMarker.Triangles(light);

                    if (triangles.Length > span.Length - vertexCount)
                    {
                        vertexCount += triangles.Length;
                        continue;
                    }

                    foreach (var offset in triangles)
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
            // The icons belong to the editor and stay smooth when the textures of the level are not filtered.
            _scratchSamp[0] = _iconSampler;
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

        if (spriteN > selectedVertices)
            DrawDepthIcons(cl, spriteN - selectedVertices, gameSprites);

        return new SelectionOverlay(this, spriteN - selectedVertices, smallVertices, selectedVertices);
    }

    private bool IsSmall(in Marker marker) => _selectedVolumeIconSize > 0.0f && marker is { Selected: true, Instance: VolumeInstance };

    // The small icons come before those that are drawn after the gizmo.
    private void SortIcons()
    {
        int Compare(in Marker a, in Marker b)
        {
            if (a.Selected != b.Selected)
                return a.Selected ? 1 : -1;

            bool isSmall = IsSmall(a);

            if (isSmall != IsSmall(b))
                return isSmall ? -1 : 1;

            int depth = b.Depth.CompareTo(a.Depth);
            return depth != 0 ? depth : a.Order.CompareTo(b.Order);
        }

        // Already ordered icons need no sort, including rooms full of coplanar markers.
        var markers = CollectionsMarshal.AsSpan(_markers);

        for (int i = 1; i < markers.Length; i++)
        {
            if (Compare(markers[i - 1], markers[i]) > 0)
            {
                _markers.Sort((a, b) => Compare(a, b));
                return;
            }
        }
    }

    // Merge the sorted streams without rebinding the atlas for adjacent icons.
    // Game sprites precede service icons at equal depth, as in the editor draw list.
    private void DrawDepthIcons(ICommandList commands, int count, SpriteRenderer? gameSprites)
    {
        int first = 0;

        if (gameSprites is not null)
        {
            int vertex = 0;

            foreach (ref readonly var marker in CollectionsMarshal.AsSpan(_markers))
            {
                if (marker.Selected)
                    break;

                if (gameSprites.HasSpritesThrough(marker.Depth))
                {
                    if (vertex > first)
                        DrawIcons(commands, _spritePipeline, first, vertex - first);

                    gameSprites.DrawThrough(commands, marker.Depth);
                    first = vertex;
                }

                vertex += marker.HasShadow ? 12 : 6;
            }
        }

        DrawIcons(commands, _spritePipeline, first, count - first);
    }

    private void DrawIcons(ICommandList cl, PipelineHandle pipeline, int first, int count)
    {
        cl.SetPipeline(pipeline);
        _scratchCbuf[0] = _spriteViewCb;
        _scratchTex[0]  = _iconAtlas;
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

    private static float IconDistanceStep(int viewportHeight) => 4096.0f * Math.Max(1, viewportHeight) / 480.0f;

    /// <summary>
    /// Gets the distance from which an icon has the size that it is drawn with. That is the distance of the icon itself, but the one of a selected volume is never larger than a size on the
    /// screen, because the handles of the gizmo are there.
    /// </summary>
    /// <param name="instance">The object of the icon.</param>
    /// <param name="isSelected">Whether the object is selected.</param>
    /// <param name="distance">The distance of the icon.</param>
    /// <param name="viewportHeight">The height of the view in pixels.</param>
    /// <param name="selectedVolumeIconSize">The size in pixels of the icon of a selected volume, or 0 when it is as large as the others.</param>
    /// <returns>The distance.</returns>
    internal static float GetIconDistance(PositionBasedObjectInstance? instance, bool isSelected, float distance, int viewportHeight, float selectedVolumeIconSize)
        => isSelected && selectedVolumeIconSize > 0.0f && instance is VolumeInstance
            ? Math.Max(distance, ServiceIconAtlas.DisplaySize * viewportHeight / selectedVolumeIconSize)
            : distance;

    internal static bool HasIconCoverage(PositionBasedObjectInstance instance, Level level, Vector2 uv, float distance, int viewportHeight)
    {
        if (!TryGetServiceIcon(instance, level, null, true, true, true, out var icon, out _))
            return false;

        return ServiceIconAtlas.Shared.HasCoverage(icon, distance / IconDistanceStep(viewportHeight), uv);
    }

    private void EmitIcons(in BillboardProjection projection, Span<SpriteVertex> span, ref int spriteN, int viewportHeight)
    {
        float step = IconDistanceStep(viewportHeight);

        foreach (ref readonly var marker in CollectionsMarshal.AsSpan(_markers))
        {
            float distance = marker.Distance;
            float fade = MathF.Min(1.0f, distance / 256.0f);
            float iconDistance = GetIconDistance(marker.Instance, marker.Selected, distance, viewportHeight, _selectedVolumeIconSize);
            var region = ServiceIconAtlas.Shared.GetRegion(marker.Icon, iconDistance / step);
            float extent = projection.MarkerHalfExtent(marker.Center, iconDistance);

            if (marker.HasShadow)
            {
                // The editor offsets the shadow by eight units in the scaled icon rectangle.
                var offset = new Vector2(1.0f, -1.0f) * ShadowOffset(distance);
                var center = projection.OffsetCenter(marker.Center, offset);
                EmitBillboard(center, extent, region, (uint)(255.0f * fade) << 24, span, ref spriteN);
            }

            uint tint = fade < 1.0f ? FadeTint(marker.Tint, fade) : marker.Tint;
            EmitBillboard(marker.Center, extent, region, tint, span, ref spriteN);
        }
    }

    private static float ShadowOffset(float distance)
    {
        return 16.0f * Level.SectorSizeUnit / (MathF.Max(1.0f, distance) * ServiceIconAtlas.DisplaySize);
    }

    private static uint FadeTint(uint tint, float fade)
    {
        var color = new Vector4(tint & 255, (tint >> 8) & 255, (tint >> 16) & 255, tint >> 24);
        return PackRgba(color * (fade / 255.0f));
    }

    private static int CollectMarkers(List<Marker> outList, ReadOnlySpan<Room> rooms, Level level, Vector3 camera,
                                          in Matrix4x4 viewProjection, in BillboardProjection projection, bool useSprites,
                                          HighlightedObjects? highlighted, Vector4 selectionTint,
                                          bool showMoveables, bool showStatics, bool showImportedGeometry,
                                          bool showVolumes, Vector4 volumeColor, bool showOtherObjects, ReadOnlySpan<GhostBlockInstance> ghosts, Vector4 ghostColor,
                                          int selectedFlybySequence, TextureAtlas? atlas, out Marker selectedMarker)
    {
        selectedMarker = default;
        int shadows = 0;
        IReadOnlyList<LightType> shadowCasters = level.Settings.Engine.Lights.DynamicShadowCasters;
        uint selRgba = PackRgba(selectionTint);

        if (!ghosts.IsEmpty)
        {
            uint tint = PackRgba(new Vector4(ghostColor.X * 0.4f, ghostColor.Y * 0.4f, ghostColor.Z * 0.4f, 0.9f));

            foreach (var ghost in ghosts)
            {
                // The handles of a selected ghost block take the place of its marker; in a full wall it has none.
                if (highlighted?.Contains(ghost) == true && ghost.Editable)
                    continue;

                var center = ghost.Center(true);
                var clip = Vector4.Transform(new Vector4(center, 1.0f), viewProjection);
                float depth = clip.W > 0.0f ? clip.Z / clip.W : float.NegativeInfinity;
                float distance = Vector3.Distance(center, camera);

                if (useSprites && !projection.IntersectsViewport(clip, projection.MarkerHalfExtent(center, distance), 0.0f))
                    continue;

                outList.Add(new Marker(center, ServiceObjectTexture.ghost_block, tint, null, distance, depth, outList.Count, false, false));
            }
        }

        foreach (var room in rooms)
        {
            if (room is null)
                continue;

            var objects = room.Objects;
            Vector3 wp = room.WorldPos;

            for (int i = 0, count = objects.Count; i < count; i++)
            {
                var obj = objects[i];

                if (obj is VolumeInstance ? !showVolumes : !showOtherObjects)
                    continue;

                if (!TryGetServiceIcon(obj, level, atlas, showMoveables, showStatics, showImportedGeometry,
                                       out ServiceObjectTexture icon, out Vector3 position))
                {
                    continue;
                }

                bool sel = highlighted is not null && highlighted.Contains(obj);
                var center = wp + position;
                bool hasShadow = obj is LightInstance { CastDynamicShadows: true } light && shadowCasters.Contains(light.Type);
                var clip = Vector4.Transform(new Vector4(center, 1.0f), viewProjection);
                float distance = Vector3.Distance(center, camera);

                // Selected lights and sounds may have visible range guides even when their icons are offscreen.
                if (useSprites && !sel)
                {
                    float padding = hasShadow ? ShadowOffset(distance) : 0.0f;

                    if (!projection.IntersectsViewport(clip, projection.MarkerHalfExtent(center, distance), padding))
                        continue;
                }

                if (hasShadow)
                    shadows++;

                uint tint = obj is VolumeInstance vol
                    ? EditorGeometryRenderer.VolumeFillColor(volumeColor, vol.Enabled, sel)
                    : sel ? selRgba : ServiceObjectColor(obj, selectedFlybySequence);
                float depth = clip.W > 0.0f ? clip.Z / clip.W : float.NegativeInfinity;
                outList.Add(new Marker(center, icon, tint, obj, distance, depth, outList.Count, hasShadow, sel));

                if (sel && highlighted?.SingleSelection == obj)
                    selectedMarker = outList[^1];
            }
        }

        return shadows;
    }

    // Per-type sprite tint. Mirrors the legacy DrawPlaceholders / DrawLights /
    // DrawSprites colour table - the icons themselves are mostly white/grey
    // detail so the tint determines the at-a-glance colour code.
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static uint ServiceObjectColor(ObjectInstance obj, int selectedFlybySequence)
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
                // Blue, except the cameras of the selected sequence, which take the hue of their sequence like its pyramids and path.
                {
                    if (fb.Sequence != selectedFlybySequence)
                        return Rgb(0.0f, 0.0f, 1.0f);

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
    // the ObjectRenderer). Sprites that have a picture in the atlas are drawn
    // by the SpriteRenderer; without an atlas none has.
    private static bool TryGetServiceIcon(ObjectInstance obj, Level level, TextureAtlas? atlas,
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
                if (ig.Model?.LoadedModel == null ||
                    ig.Model.LoadedModel.Meshes.Count == 0 || ig.Hidden)
                { icon = ServiceObjectTexture.imp_geo; pos = ig.Position; return true; }
                break;
            case SpriteInstance sprite:
                if (atlas is null || !atlas.HasPicture(sprite))
                { icon = ServiceObjectTexture.unknown; pos = sprite.Position; return true; }
                break;
        }

        icon = ServiceObjectTexture.unknown; pos = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void EmitBillboard(Vector3 centre, float h, Vector4 region, uint tint,
                                       Span<SpriteVertex> v, ref int n)
    {
        if (n + 6 > v.Length) { n += 6; return; }

        float u0 = region.X, v0 = region.Y, u1 = region.Z, v1 = region.W;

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

    private static int BuildRangeLines(Span<LineVertex> vertices, Level level, in Marker marker, bool showLightMeshes)
    {
        int count = 0;

        switch (marker.Instance)
        {
            case SoundSourceInstance source:
                int sectors = SoundRange(level, source.SoundId);

                if (sectors > 0)
                    EmitWireSphere(marker.Center, sectors * Level.SectorSizeUnit, marker.Tint, vertices, ref count);

                break;

            case LightInstance light when showLightMeshes:
                EmitLightVolume(marker.Center, light, vertices, ref count);
                break;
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
        if (range <= 0.0f || width < 0.0f)
            return;

        // The editor scales the diameter linearly relative to a cone one sector wide and deep.
        float length = range * LightRangeToWorld;

        if (width == 0.0f)
        {
            Push(model.Translation, color, vertices, ref count);
            Push(Vector3.Transform(Vector3.UnitZ * length, model), color, vertices, ref count);
            return;
        }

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

    private static void EmitWireSphere(Vector3 centre, float radius, uint color, Span<LineVertex> vertices, ref int count)
    {
        foreach (var point in UnitSphere.Range.Edges)
            Push(centre + point * radius, color, vertices, ref count);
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
