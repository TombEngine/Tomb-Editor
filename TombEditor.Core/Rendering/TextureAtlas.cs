using NLog;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Threading.Tasks;
using TombLib;
using TombLib.Graphics;
using TombLib.Imaging;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Rendering;

/// <summary>
/// Packs level textures, sector overlays and a white fallback pixel into one texture array.
/// Room and WAD faces use a separate region for each sampled rectangle. Replicating
/// its edge pixels in the gutter prevents filtering from reading neighboring tiles.
/// Imported geometry uses whole images with opposite edges in the gutter so that
/// bilinear filtering repeats across UV seams. The address mode is part of the key.
///
/// <para>The pool spills to a new layer when the current one runs out of
/// room. A huge level with imported geometries used to saturate the single
/// 4096^2 page and fall back to the white pixel (textures disappeared in face-
/// edit mode); spreading across multiple array layers absorbs that case --
/// the array texture binds once, the layer index lives in a per-vertex
/// attribute, so the shader still only sees one Texture2DArray.</para>
/// </summary>
public sealed class TextureAtlas : IDisposable
{
    public TextureHandle Texture { get; private set; }
    public SamplerHandle Sampler { get; }
    public SamplerHandle PointSampler { get; }
    public VectorInt2    Size       { get; }
    public int LayerCount { get; private set; }

    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    // Only populated layers are allocated on the GPU.
    public const int MaxLayers = 16;

    /// <summary>
    /// The side of a layer: eight textures of 512 pixels with their gutters. Four textures of 1024, two of 2048 or one of 4096 fit side by side as well.
    /// At 4096, the gutters left room for only one texture of 2048 on a layer, and levels with many large textures were shown at a reduced size.
    /// </summary>
    public const int DefaultSize = 8 * (512 + 2 * Gutter);

    private readonly IRhiDevice _device;
    private readonly RectPackerSimpleStack[] _packers;
    private readonly Level _level;
    private readonly int _initialLayers;
    private readonly int _regionLimit;
    private bool _requiresRepack;
    private readonly HashSet<Room> _mappedRooms = [];
    private readonly Dictionary<TexRegion, (int Layer, VectorInt2 Origin, Vector2 Scale)> _regions = new();
    // Whether a region has pixels that are not solid, looked up when a room face first asks.
    private readonly Dictionary<TexRegion, bool> _transparency = [];
    // The regions of the animations that the view plays, which no room is painted with.
    private readonly HashSet<TexRegion> _animationRegions = [];
    // The sprites of the particle effects, in the engines whose rooms have no sprites.
    private readonly HashSet<TexRegion> _effectRegions = [];
    private readonly Dictionary<SectorTexture, (int Layer, VectorInt2 Origin, VectorInt2 Size)> _sectorOverlays = new();
    private readonly (int Layer, VectorInt2 Origin) _whitePixel;
    // Legacy V1 fallback patterns -- packed once into the atlas so the room
    // renderer can route faces with unavailable source files / out-of-range
    // tex coords to a distinctive checker pattern instead of the white pixel.
    private (int Layer, VectorInt2 Origin, VectorInt2 Size) _unavailablePattern;
    private (int Layer, VectorInt2 Origin, VectorInt2 Size) _outOfBoundsPattern;

    private static readonly Lazy<(SectorTexture, ImageC)[]> s_sectorOverlays = new(LoadSectorOverlays);

    private static (SectorTexture, ImageC)[] LoadSectorOverlays()
    {
        var textures = Array.FindAll(Enum.GetValues<SectorTexture>(), texture => texture != SectorTexture.None);
        var images = new (SectorTexture, ImageC)[textures.Length];
        Parallel.For(0, textures.Length, i => images[i] = (textures[i], ViewportTextures.Load(textures[i])));
        return images;
    }

    // Edge-replicated gutter around every packed entry. The legacy allocator
    // used 1 px and never showed seams; 4 px is a generous margin for the
    // anisotropic footprint at oblique angles without wasting much atlas area.
    private const int Gutter = 4;

    /// <summary>A part of a texture that lies in one piece on a layer. A part that scrolls lies there several times side by side, so that a face never shows more than what is there.</summary>
    internal readonly record struct TexRegion(Texture Texture, int X, int Y, int W, int H, bool Repeat = false, int TilesX = 1, int TilesY = 1)
    {
        // A level texture compares by its path, and a save can rewrite the path while its region is a key here. So the object itself counts.
        public bool Equals(TexRegion other)
            => (X, Y, W, H, Repeat, TilesX, TilesY) == (other.X, other.Y, other.W, other.H, other.Repeat, other.TilesX, other.TilesY)
                && (ReferenceEquals(Texture, other.Texture) || (Texture is not LevelTexture && Texture.Equals(other.Texture)));

        public override int GetHashCode()
            => HashCode.Combine(Texture is LevelTexture ? RuntimeHelpers.GetHashCode(Texture) : Texture.GetHashCode(), X, Y, W, H, HashCode.Combine(Repeat, TilesX, TilesY));
    }

    private readonly record struct PackJob(
        int Layer, VectorInt2 InnerOrigin, byte[] Src, int SrcStride, int SrcX, int SrcY, int W, int H,
        int SourceWidth = 0, int SourceHeight = 0, bool Repeat = false);

    public TextureAtlas(IRhiDevice device, Level level, int atlasSize = DefaultSize,
        ObjectTextureQuality quality = ObjectTextureQuality.High, int maxLayers = MaxLayers)
    {
        _device = device;
        _level = level;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(atlasSize, 2 * Gutter);
        Size = new VectorInt2(atlasSize, atlasSize);

        ArgumentOutOfRangeException.ThrowIfLessThan(maxLayers, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxLayers, MaxLayers);
        _packers = new RectPackerSimpleStack[maxLayers];

        var regionSet = new HashSet<TexRegion>();
        var objectRegions = new HashSet<TexRegion>();

        void CollectMesh(WadMesh? mesh)
        {
            if (mesh == null) return;
            foreach (var poly in mesh.Polys)
            {
                var ta = poly.Texture;
                if (poly.Shape == WadPolygonShape.Triangle)
                    CollectFace(objectRegions, ta.Texture, ta.TexCoord0, ta.TexCoord1, ta.TexCoord2);
                else
                    CollectFace(objectRegions, ta.Texture, ta.TexCoord0, ta.TexCoord1, ta.TexCoord2, ta.TexCoord3);
            }
        }

        foreach (var room in level.Rooms)
        {
            if (room is not null)
                _mappedRooms.Add(room);
        }

        Parallel.ForEach(level.Rooms,
            () => new HashSet<TexRegion>(),
            (room, _, localSet) =>
            {
                if (room is not null)
                    foreach (TextureArea ta in GetTexturesOfTriangles(room))
                        CollectFace(localSet, ta.Texture, ta.TexCoord0, ta.TexCoord1, ta.TexCoord2);
                return localSet;
            },
            localSet => { lock (regionSet) regionSet.UnionWith(localSet); });

        if (level.Settings?.Wads != null)
            foreach (var refWad in level.Settings.Wads)
            {
                if (refWad?.Wad == null) continue;
                foreach (var staticMesh in refWad.Wad.Statics.Values)
                    CollectMesh(staticMesh.Mesh);
                foreach (var moveable in refWad.Wad.Moveables.Values)
                {
                    if (level.Settings.Engine.Wads.HasSkinnedMeshes)
                        CollectMesh(moveable.Skin);

                    foreach (var bone in moveable.Bones)
                        CollectMesh(bone?.Mesh);
                }
            }

        if (level.Settings != null)
        {
            if (level.Settings.Engine.Wads.HorizonSlot is { } horizonSlot)
            {
                var horizon = level.Settings.WadTryGetMoveable(new WadMoveableId(horizonSlot));
                if (horizon != null)
                    foreach (var bone in horizon.Bones)
                        CollectMesh(bone?.Mesh);
            }
        }

        // Imported geometry -- pack the whole source page once per material
        // texture (deduped via the HashSet). Per-triangle packing fragments
        // the atlas badly when an OBJ has thousands of polys sampling
        // overlapping sub-regions of the same page, and large levels with
        // many imported geos saturate the pool well before per-image would.
        if (level.Settings?.ImportedGeometries != null)
            foreach (var ig in level.Settings.ImportedGeometries)
            {
                if (ig?.LoadedModel?.Meshes == null) continue;
                foreach (var mesh in ig.LoadedModel.Meshes)
                    foreach (var submesh in mesh.Submeshes.Values)
                        if (submesh.Material?.Texture is { IsAvailable: true } texture && texture.Image.Width > 0 && texture.Image.Height > 0)
                            regionSet.Add(new TexRegion(texture, 0, 0, texture.Image.Width, texture.Image.Height, Repeat: true));
            }

        if (level.Settings != null &&
            level.Settings.Engine.Objects.HasRoomSprites)
        {
            SpriteSequences = level.Settings.WadGetAllSpriteSequences();

            foreach (var kv in SpriteSequences)
            {
                var seq = kv.Value;
                if (seq?.Sprites == null) continue;
                foreach (var sprite in seq.Sprites)
                    CollectWholeImage(regionSet, sprite.Texture);
            }
        }

        // Object quality settings only affect regions used exclusively by WAD meshes.
        objectRegions.ExceptWith(regionSet);
        regionSet.UnionWith(objectRegions);
        int limit = quality switch
        {
            ObjectTextureQuality.High => 2048,
            ObjectTextureQuality.Medium => 256,
            _ => 128
        };

        var sortedRegions = new List<TexRegion>(regionSet);
        sortedRegions.Sort((a, b) => ((long)b.W * b.H).CompareTo((long)a.W * a.H));
        var packJobs = new List<PackJob>();
        _regionLimit = atlasSize - 2 * Gutter;

        // Retry the layout before allocating GPU memory. Preserve small tiles and full-resolution editor overlays.
        int usedLayers;
        VectorInt2 whiteBlock;

        while (!TryLayout(sortedRegions, objectRegions, limit, packJobs, out usedLayers, out whiteBlock))
        {
            if (_regionLimit == 1)
                throw new InvalidOperationException("The level atlas cannot fit the editor overlays and minimum texture regions.");

            // Two smaller regions including their gutters must fit in the previous footprint.
            _regionLimit = Math.Max(1, (_regionLimit - 2 * Gutter) / 2);
            _logger.Warn("Level atlas exceeded {0} layers. Retrying with texture regions up to {1} pixels per side.", maxLayers, _regionLimit);
        }

        _sectorOverlays.TryGetValue(SectorTexture.texture_unavailable, out _unavailablePattern);
        _sectorOverlays.TryGetValue(SectorTexture.texture_coord_out_of_bounds, out _outOfBoundsPattern);

        // The shader samples a texture array even when the level fits in one layer.
        _whitePixel = (0, new VectorInt2(whiteBlock.X + 1, whiteBlock.Y + 1));
        _initialLayers = usedLayers;
        LayerCount = usedLayers;
        if (usedLayers > 1)
            _logger.Info("Level atlas pool: {0}/{1} layers populated.", usedLayers, maxLayers);

        Texture = CreateArray(usedLayers);

        try
        {
            UploadLayers(packJobs, whiteBlock);
            PointSampler = device.CreateSampler(new SamplerDesc(FilterMode.Nearest, AddressMode.Mirror));
            Sampler = device.CreateSampler(new SamplerDesc(FilterMode.Anisotropic, AddressMode.Mirror, maxAnisotropy: 4));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private TextureHandle CreateArray(int layers)
    {
        return _device.CreateTexture(new TextureDesc(TextureKind.Texture2DArray, Size.X, Size.Y,
            Format.B8G8R8A8_UNorm, TextureBindFlags.ShaderResource, arrayLayers: layers, debugName: "LevelAtlas"), []);
    }

    private bool TryLayout(List<TexRegion> regions, HashSet<TexRegion> objectRegions, int objectLimit,
        List<PackJob> jobs, out int layers, out VectorInt2 whiteBlock)
    {
        jobs.Clear();
        _regions.Clear();
        _transparency.Clear();
        _sectorOverlays.Clear();

        for (int i = 0; i < _packers.Length; i++)
            _packers[i] = new RectPackerSimpleStack(Size);

        layers = 1;
        whiteBlock = _packers[0].TryAdd(new VectorInt2(3, 3))
            ?? throw new InvalidOperationException("Atlas too small for the reserved white pixel.");

        foreach (var (overlay, image) in s_sectorOverlays.Value)
        {
            if (!TryPackPool(_packers, image.Width, image.Height, ref layers, out int layer, out var inner))
                return false;

            _sectorOverlays.Add(overlay, (layer, inner, new VectorInt2(image.Width, image.Height)));
            jobs.Add(new PackJob(layer, inner, image.ToByteArray(), image.Width * 4, 0, 0, image.Width, image.Height));
        }

        foreach (var region in regions)
        {
            var source = region.Texture.Image;
            int longest = Math.Max(source.Width, source.Height);
            int width = region.W;
            int height = region.H;

            if (longest > objectLimit && objectRegions.Contains(region))
            {
                width = Math.Max(1, (int)((long)width * objectLimit / longest));
                height = Math.Max(1, (int)((long)height * objectLimit / longest));
            }

            width = Math.Min(width, _regionLimit);
            height = Math.Min(height, _regionLimit);

            if (!TryPackPool(_packers, width, height, ref layers, out int layer, out var inner))
                return false;

            var scale = new Vector2((float)width / region.W, (float)height / region.H);
            _regions.Add(region, (layer, inner, scale));
            jobs.Add(new PackJob(layer, inner, source.ToByteArray(), source.Width * 4,
                region.X, region.Y, width, height, region.W, region.H, region.Repeat));
        }

        return true;
    }

    private void UploadLayers(List<PackJob> jobs, VectorInt2 whiteBlock)
    {
        var groups = jobs.ToLookup(job => job.Layer);
        var extents = new VectorInt2[LayerCount];
        extents[0] = new VectorInt2(whiteBlock.X + 3, whiteBlock.Y + 3);

        foreach (var job in jobs)
        {
            ref var extent = ref extents[job.Layer];
            extent.X = Math.Max(extent.X, job.InnerOrigin.X + job.W + Gutter);
            extent.Y = Math.Max(extent.Y, job.InnerOrigin.Y + job.H + Gutter);
        }

        if (extents.Any(extent => extent != Size))
            _device.ClearTexture(Texture);

        var bytes = ArrayPool<byte>.Shared.Rent(extents.Max(extent => checked(extent.X * extent.Y * 4)));

        try
        {
            for (int layer = 0; layer < LayerCount; layer++)
            {
                var extent = extents[layer];
                int stride = extent.X * 4;
                int length = extent.Y * stride;
                Array.Clear(bytes, 0, length);

                if (layer == 0)
                {
                    for (int row = 0; row < 3; row++)
                        bytes.AsSpan((whiteBlock.Y + row) * stride + whiteBlock.X * 4, 12).Fill(byte.MaxValue);
                }

                // Packed rectangles include their gutters and never overlap.
                Parallel.ForEach(groups[layer], job => BlitRegion(bytes, extent.X, job.InnerOrigin, job));
                _device.UpdateTexture(Texture, layer, 0, 0, extent.X, extent.Y, stride, bytes.AsSpan(0, length));
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(bytes);
        }
    }

    private static void BlitRegion(byte[] destination, int stridePixels, VectorInt2 origin, in PackJob job)
    {
        bool resize = job.SourceWidth > job.W || job.SourceHeight > job.H;

        if (job.Repeat)
        {
            var source = resize ? ResizeRegion(job) : job.Src;
            int start = (origin.Y - Gutter) * stridePixels + origin.X - Gutter;
            ImportedAtlasGeometry.CopyRepeatingImage(MemoryMarshal.Cast<byte, uint>(source.AsSpan()), job.W, job.H,
                MemoryMarshal.Cast<byte, uint>(destination.AsSpan())[start..], stridePixels, Gutter);
        }
        else if (resize)
        {
            var pixels = ResizeRegion(job);
            BlitAndPad(destination, stridePixels, origin, pixels, job.W * 4, 0, 0, job.W, job.H);
        }
        else
        {
            BlitAndPad(destination, stridePixels, origin, job.Src, job.SrcStride, job.SrcX, job.SrcY, job.W, job.H);
        }
    }

    internal void InvalidateRoom(Room room) => _mappedRooms.Remove(room);

    /// <summary>Appends newly painted regions without moving existing UVs. A full pool requires repacking.</summary>
    internal bool TryIncludeRooms(ReadOnlySpan<Room> rooms)
    {
        if (_requiresRepack)
            return false;

        int layers = LayerCount;
        bool checkUnusedLayers = layers > _initialLayers;
        List<PackJob>? pending = null;

        foreach (var room in rooms)
        {
            if (_mappedRooms.Contains(room))
                continue;

            foreach (TextureArea area in GetTexturesOfTriangles(room))
            {
                if (!TryComputeRegion(area, out var region) || _regions.ContainsKey(region))
                    continue;

                // If this edit fails, the packers and cached mappings must be rebuilt together.
                _requiresRepack = true;

                if (!TryAddRegion(region, ref layers, ref checkUnusedLayers, ref pending))
                    return false;
            }

            _mappedRooms.Add(room);
        }

        if (pending is not null)
            GrowArray(layers, pending);

        _requiresRepack = false;
        return true;
    }

    /// <summary>Appends the regions of animations without moving existing UVs. A region without room is left out (see <see cref="TryMapRegion"/>).</summary>
    /// <param name="regions">The regions.</param>
    internal void IncludeAnimations(IEnumerable<TexRegion> regions)
        => Include(regions, _animationRegions);

    /// <summary>Appends the sprites of an effect, as <see cref="IncludeAnimations"/> does. They stay as long as the atlas.</summary>
    /// <param name="sequence">The sprites.</param>
    internal void IncludeSprites(WadSpriteSequence sequence)
    {
        var regions = new HashSet<TexRegion>();

        foreach (WadSprite sprite in sequence.Sprites)
            CollectWholeImage(regions, sprite.Texture);

        Include(regions, _effectRegions);
    }

    // The kept regions stay although no room is painted with them.
    private void Include(IEnumerable<TexRegion> regions, HashSet<TexRegion> kept)
    {
        int layers = LayerCount;
        bool checkUnusedLayers = layers > _initialLayers;
        List<PackJob>? pending = null;

        foreach (var region in regions)
        {
            kept.Add(region);

            if (!_regions.ContainsKey(region) && !TryAddRegion(region, ref layers, ref checkUnusedLayers, ref pending))
                kept.Remove(region);
        }

        if (pending is null)
            return;

        // A failure leaves regions without pixels, so the atlas must be built again.
        _requiresRepack = true;
        GrowArray(layers, pending);
        _requiresRepack = false;
    }

    /// <summary>Gives the regions of animations back to the rooms.</summary>
    internal void ForgetAnimations() => _animationRegions.Clear();

    /// <summary>Gets the place of a region, unless it has none.</summary>
    internal bool TryMapRegion(in TexRegion region, out FaceUvMapper mapper)
    {
        bool found = _regions.TryGetValue(region, out var entry);
        mapper = found ? new FaceUvMapper(entry.Origin, new VectorInt2(region.X, region.Y), Size, entry.Layer, entry.Scale) : default;
        return found;
    }

    // Finds room for a region and uploads it, or lists it when its layer does not exist yet.
    private bool TryAddRegion(in TexRegion region, ref int layers, ref bool checkUnusedLayers, ref List<PackJob>? pending)
    {
        int fullWidth = region.W * region.TilesX;
        int fullHeight = region.H * region.TilesY;
        int width = Math.Min(fullWidth, _regionLimit);
        int height = Math.Min(fullHeight, _regionLimit);

        var pool = _packers.AsSpan(0, checkUnusedLayers ? layers : _packers.Length);

        if (!TryPackPool(pool, width, height, ref layers, out int layer, out var origin))
        {
            if (!checkUnusedLayers)
                return false;

            // Only scan the level when the next allocation would grow the array.
            checkUnusedLayers = false;
            ReclaimUnusedPaintLayers();

            if (!TryPackPool(_packers, width, height, ref layers, out layer, out origin))
                return false;
        }

        var image = region.Texture.Image;
        var job = region is { TilesX: 1, TilesY: 1 }
            ? new PackJob(layer, origin, image.ToByteArray(), image.Width * 4, region.X, region.Y, width, height, region.W, region.H)
            : new PackJob(layer, origin, CopyTiles(region), fullWidth * 4, 0, 0, width, height, fullWidth, fullHeight);

        _regions.Add(region, (layer, origin, new Vector2((float)width / fullWidth, (float)height / fullHeight)));

        if (layer < LayerCount)
            UploadRegion(Texture, job);
        else
            (pending ??= []).Add(job);

        return true;
    }

    private static byte[] CopyTiles(in TexRegion region)
    {
        var image = region.Texture.Image;
        byte[] source = image.ToByteArray();
        int rowBytes = region.W * 4;
        var tiles = new byte[rowBytes * region.TilesX * region.H * region.TilesY];

        for (int start = 0, row = 0; start < tiles.Length; start += rowBytes, row++)
        {
            int y = region.Y + row / region.TilesX % region.H;
            Buffer.BlockCopy(source, (y * image.Width + region.X) * 4, tiles, start, rowBytes);
        }

        return tiles;
    }

    private static IEnumerable<TextureArea> GetTexturesOfTriangles(Room room)
    {
        IEnumerable<TextureArea> textures = room.Drawn.GetTriangles().Select(triangle => room.Drawn.TextureOfTriangle(triangle.Face, triangle.FirstVertex));

        return room.Added is { } added ? textures.Concat(AddedRoomTriangles.Get(added).Select(static triangle => triangle.InAtlas)) : textures;
    }

    private static bool TryComputeRegion(in TextureArea area, out TexRegion region)
    {
        ReadOnlySpan<Vector2> coordinates = [area.TexCoord0, area.TexCoord1, area.TexCoord2];
        return TryComputeRegion(area.Texture, coordinates, out region);
    }

    /// <summary>Whether the part of the texture that the triangle shows has pixels that are not solid.</summary>
    internal bool HasTransparency(in TextureArea area)
    {
        return TryComputeRegion(area, out var region) && HasTransparency(region);
    }

    /// <summary>Whether a region has pixels that are not solid.</summary>
    internal bool HasTransparency(in TexRegion region)
    {
        if (!_transparency.TryGetValue(region, out bool transparent))
        {
            transparent = region.Texture.Image.HasAlpha(false, region.X, region.Y, region.W, region.H) != BlendMode.Normal;
            _transparency.Add(region, transparent);
        }

        return transparent;
    }

    // Only appended layers contain nothing but room paint, animations and sprites of effects. Check all rooms, including those
    // outside the frustum, before paying for another GPU allocation.
    private void ReclaimUnusedPaintLayers()
    {
        int remaining = LayerCount - _initialLayers;
        Span<bool> referenced = stackalloc bool[MaxLayers];
        referenced.Clear();

        foreach (var region in _animationRegions)
        {
            if (IsFirstOnItsLayer(region, referenced) && --remaining == 0)
                return;
        }

        foreach (var region in _effectRegions)
        {
            if (IsFirstOnItsLayer(region, referenced) && --remaining == 0)
                return;
        }

        foreach (var room in _level.Rooms)
        {
            if (room is null)
                continue;

            foreach (TextureArea area in GetTexturesOfTriangles(room))
            {
                if (TryComputeRegion(area, out var region) && IsFirstOnItsLayer(region, referenced) && --remaining == 0)
                    return;
            }
        }

        // Nothing in these layers is in use. Their old UVs must not be used if the
        // user later restores a previous texture through undo.
        foreach (var (region, entry) in _regions)
        {
            if (entry.Layer >= _initialLayers && !referenced[entry.Layer])
                _regions.Remove(region);
        }

        for (int layer = _initialLayers; layer < LayerCount; layer++)
        {
            if (!referenced[layer])
                _packers[layer] = new RectPackerSimpleStack(Size);
        }
    }

    // Marks the appended layer of a region that is in use. False when the region has none, or when another region marked it already.
    private bool IsFirstOnItsLayer(in TexRegion region, Span<bool> referenced)
    {
        if (!_regions.TryGetValue(region, out var entry) || entry.Layer < _initialLayers || entry.Layer >= LayerCount || referenced[entry.Layer])
            return false;

        referenced[entry.Layer] = true;
        return true;
    }

    // One replacement per frame keeps old mesh UVs and layer indices valid, even for bulk edits.
    private void GrowArray(int layers, List<PackJob> pending)
    {
        var replacement = CreateArray(layers);

        try
        {
            _device.ClearTexture(replacement, LayerCount);
            _device.CopyTextureLayers(Texture, replacement);

            foreach (var job in pending)
                UploadRegion(replacement, job);
        }
        catch
        {
            _device.Destroy(replacement);
            throw;
        }

        _device.Destroy(Texture);
        Texture = replacement;
        LayerCount = layers;
    }

    private void UploadRegion(TextureHandle target, in PackJob job)
    {
        int width = job.W + 2 * Gutter;
        int height = job.H + 2 * Gutter;
        int length = width * height * 4;
        var bytes = ArrayPool<byte>.Shared.Rent(length);

        try
        {
            BlitRegion(bytes, width, new VectorInt2(Gutter, Gutter), job);
            _device.UpdateTexture(target, job.Layer, job.InnerOrigin.X - Gutter, job.InnerOrigin.Y - Gutter,
                width, height, width * 4, bytes.AsSpan(0, length));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(bytes);
        }
    }

    // ===================================================== Region collection

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void CollectFace(HashSet<TexRegion> set, Texture? texture,
                                    Vector2 a, Vector2 b)
    {
        Span<Vector2> coords = stackalloc Vector2[2] { a, b };
        if (TryComputeRegion(texture, coords, out var region))
            set.Add(region);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void CollectFace(HashSet<TexRegion> set, Texture? texture,
                                    Vector2 a, Vector2 b, Vector2 c)
    {
        Span<Vector2> coords = stackalloc Vector2[3] { a, b, c };
        if (TryComputeRegion(texture, coords, out var region))
            set.Add(region);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void CollectFace(HashSet<TexRegion> set, Texture? texture,
                                    Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        Span<Vector2> coords = stackalloc Vector2[4] { a, b, c, d };
        if (TryComputeRegion(texture, coords, out var region))
            set.Add(region);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static void CollectWholeImage(HashSet<TexRegion> set, Texture? texture)
    {
        if (texture?.Image == null || texture.Image.Width <= 0 || texture.Image.Height <= 0)
            return;
        CollectFace(set, texture, Vector2.Zero,
                    new Vector2(texture.Image.Width, texture.Image.Height), Vector2.Zero);
    }


    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    internal static bool TryComputeRegion(Texture? texture, ReadOnlySpan<Vector2> faceCoords,
                                          out TexRegion region)
    {
        region = default;
        if (texture == null || texture is TextureInvisible || texture.IsUnavailable
            || faceCoords.Length == 0)
            return false;

        int imageW = texture.Image.Width;
        int imageH = texture.Image.Height;
        if (imageW <= 0 || imageH <= 0) return false;

        Vector2 min = faceCoords[0], max = faceCoords[0];
        for (int i = 1; i < faceCoords.Length; i++)
        {
            min = Vector2.Min(min, faceCoords[i]);
            max = Vector2.Max(max, faceCoords[i]);
        }

        int x0 = Math.Clamp((int)MathF.Floor(min.X),   0, imageW);
        int y0 = Math.Clamp((int)MathF.Floor(min.Y),   0, imageH);
        int x1 = Math.Clamp((int)MathF.Ceiling(max.X), 0, imageW);
        int y1 = Math.Clamp((int)MathF.Ceiling(max.Y), 0, imageH);
        if (x1 <= x0) { x0 = Math.Min(x0, imageW - 1); x1 = x0 + 1; }
        if (y1 <= y0) { y0 = Math.Min(y0, imageH - 1); y1 = y0 + 1; }
        if (x0 < 0 || y0 < 0) return false;

        region = new TexRegion(texture, x0, y0, x1 - x0, y1 - y0);
        return true;
    }

    // ============================================================== Packing

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static bool TryPackPool(ReadOnlySpan<RectPackerSimpleStack> packers, int w, int h,
                                    ref int usedLayers, out int layer, out VectorInt2 innerOrigin)
    {
        for (int i = 0; i < packers.Length; i++)
        {
            if (!TryPack(packers[i], w, h, out innerOrigin))
                continue;
            layer = i;
            if (i + 1 > usedLayers) usedLayers = i + 1;
            return true;
        }
        layer = 0;
        innerOrigin = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static bool TryPack(RectPackerSimpleStack packer, int w, int h, out VectorInt2 innerOrigin)
    {
        innerOrigin = default;
        var pos = packer.TryAdd(new VectorInt2(w + Gutter * 2, h + Gutter * 2));
        if (pos == null) return false;
        innerOrigin = new VectorInt2(pos.Value.X + Gutter, pos.Value.Y + Gutter);
        return true;
    }

    private static byte[] ResizeRegion(in PackJob job)
    {
        var pixels = new byte[job.W * job.H * 4];
        ImageResampler.Resize(job.Src.AsSpan(job.SrcY * job.SrcStride + job.SrcX * 4), job.SrcStride,
            job.SourceWidth, job.SourceHeight, pixels, job.W, job.H, ResampleFilter.Box);
        return pixels;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static unsafe void BlitAndPad(byte[] atlasBytes, int atlasSize, VectorInt2 origin,
                                          byte[] src, int srcStride, int srcX, int srcY, int w, int h)
    {
        int rowBytes = w * 4;

        fixed (byte* atlasPtr = atlasBytes)
        fixed (byte* srcPtr   = src)
        {
            for (int y = 0; y < h; y++)
            {
                byte* dst = atlasPtr + ((origin.Y + y) * atlasSize + origin.X) * 4;
                byte* s   = srcPtr   + (srcY + y) * srcStride + srcX * 4;
                SimdMemcpy(dst, s, rowBytes);
            }

            byte* topSrc = atlasPtr + ( origin.Y          * atlasSize + origin.X) * 4;
            byte* botSrc = atlasPtr + ((origin.Y + h - 1) * atlasSize + origin.X) * 4;
            for (int g = 1; g <= Gutter; g++)
            {
                SimdMemcpy(atlasPtr + ((origin.Y - g)         * atlasSize + origin.X) * 4, topSrc, rowBytes);
                SimdMemcpy(atlasPtr + ((origin.Y + h - 1 + g) * atlasSize + origin.X) * 4, botSrc, rowBytes);
            }

            for (int y = -Gutter; y < h + Gutter; y++)
            {
                int yClamped = y < 0 ? 0 : (y >= h ? h - 1 : y);
                byte* rowBase = atlasPtr + ((origin.Y + y) * atlasSize) * 4;
                uint  leftPx  = *(uint*)(atlasPtr + ((origin.Y + yClamped) * atlasSize + origin.X)         * 4);
                uint  rightPx = *(uint*)(atlasPtr + ((origin.Y + yClamped) * atlasSize + origin.X + w - 1) * 4);
                for (int g = 1; g <= Gutter; g++)
                {
                    *(uint*)(rowBase + (origin.X - g)         * 4) = leftPx;
                    *(uint*)(rowBase + (origin.X + w - 1 + g) * 4) = rightPx;
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static unsafe void SimdMemcpy(byte* dst, byte* src, int byteCount)
    {
        int i = 0;
        if (Avx2.IsSupported)
        {
            int n = byteCount & ~31;
            for (; i < n; i += 32)
                Avx.Store(dst + i, Avx.LoadVector256(src + i));
        }
        else if (Sse2.IsSupported)
        {
            int n = byteCount & ~15;
            for (; i < n; i += 16)
                Sse2.Store(dst + i, Sse2.LoadVector128(src + i));
        }
        for (; i < byteCount; i++) dst[i] = src[i];
    }

    // ============================================================ Public API

    /// <summary>UV of the reserved 1x1 white pixel (the no-texture fallback).</summary>
    public Vector2 WhitePixelUv => new(
        (_whitePixel.Origin.X + 0.5f) / Size.X,
        (_whitePixel.Origin.Y + 0.5f) / Size.Y);

    /// <summary>Array layer of the reserved white pixel (always layer 0).</summary>
    public int WhitePixelLayer => _whitePixel.Layer;

    internal FaceUvMapper MapImported(Texture? texture)
    {
        if (texture is not null && _regions.TryGetValue(new TexRegion(texture, 0, 0, texture.Image.Width, texture.Image.Height, Repeat: true), out var entry))
            return new FaceUvMapper(entry.Origin, default, Size, entry.Layer, entry.Scale);

        return new FaceUvMapper(WhitePixelUv, _whitePixel.Layer);
    }

    public FaceUvMapper MapFace(Texture? texture, ReadOnlySpan<Vector2> faceCoords)
    {
        if (TryComputeRegion(texture, faceCoords, out var region)
            && _regions.TryGetValue(region, out var entry))
            return new FaceUvMapper(entry.Origin, new VectorInt2(region.X, region.Y), Size, entry.Layer, entry.Scale);
        return new FaceUvMapper(WhitePixelUv, _whitePixel.Layer);
    }

    public FaceUvMapper MapFace(Texture? texture, Vector2 a, Vector2 b)
    {
        Span<Vector2> coords = stackalloc Vector2[2] { a, b };
        return MapFace(texture, coords);
    }

    public FaceUvMapper MapFace(Texture? texture, Vector2 a, Vector2 b, Vector2 c)
    {
        Span<Vector2> coords = stackalloc Vector2[3] { a, b, c };
        return MapFace(texture, coords);
    }

    public FaceUvMapper MapFace(Texture? texture, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        Span<Vector2> coords = stackalloc Vector2[4] { a, b, c, d };
        return MapFace(texture, coords);
    }

    /// <summary>
    /// Atlas (layer, UV) for a sector-overlay sprite (slope arrow, slide, cross, ...).
    /// <paramref name="faceUv"/> is the per-vertex (0..1) coordinate inside
    /// the sprite. Returns the white-pixel (layer, UV) when the sprite is missing.
    /// </summary>
    public (int Layer, Vector2 Uv) GetSectorOverlayUv(SectorTexture st, Vector2 faceUv)
    {
        if (st == SectorTexture.None || !_sectorOverlays.TryGetValue(st, out var rect))
            return (_whitePixel.Layer, WhitePixelUv);
        return (rect.Layer, new Vector2(
            (rect.Origin.X + faceUv.X * rect.Size.X) / Size.X,
            (rect.Origin.Y + faceUv.Y * rect.Size.Y) / Size.Y));
    }

    /// <summary>
    /// Atlas (layer, UV) for the legacy "texture file missing" pattern, tiled
    /// across a face using its editor UV ({-1, 0, 1} sector-corner space).
    /// Mirrors the legacy Dx11RenderingDevice.TextureUnavailable path.
    /// Falls back to the white pixel if the pattern couldn't be packed.
    /// </summary>
    public (int Layer, Vector2 Uv) GetUnavailableUv(Vector2 editorUv)
        => MapPatternByEditorUv(_unavailablePattern, editorUv);

    /// <summary>
    /// Atlas (layer, UV) for the legacy "tex coords out of bounds" pattern,
    /// tiled across a face using its editor UV. Mirrors the legacy
    /// Dx11RenderingDevice.TextureCoordOutOfBounds path.
    /// </summary>
    public (int Layer, Vector2 Uv) GetOutOfBoundsUv(Vector2 editorUv)
        => MapPatternByEditorUv(_outOfBoundsPattern, editorUv);

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private (int Layer, Vector2 Uv) MapPatternByEditorUv(
        (int Layer, VectorInt2 Origin, VectorInt2 Size) pattern, Vector2 editorUv)
    {
        if (pattern.Size.X == 0 || pattern.Size.Y == 0)
            return (_whitePixel.Layer, WhitePixelUv);
        // Legacy formula: Vector2.Abs(editorUv) * (imageSize - 1) + 0.5
        // -- maps the {-1, 0, 1} sector corner range to a pixel walk across
        // the pattern image, with the +0.5 nudging into the center of the
        // texel so bilinear filtering doesn't sample neighbouring atlas data.
        Vector2 abs = Vector2.Abs(editorUv);
        Vector2 pxInPattern = abs * new Vector2(pattern.Size.X - 1, pattern.Size.Y - 1)
                              + new Vector2(0.5f);
        return (pattern.Layer, new Vector2(
            (pattern.Origin.X + pxInPattern.X) / Size.X,
            (pattern.Origin.Y + pxInPattern.Y) / Size.Y));
    }

    private IReadOnlyDictionary<WadSpriteSequenceId, WadSpriteSequence>? SpriteSequences { get; }

    internal bool HasSpriteSequences => SpriteSequences is { Count: > 0 };

    // Match the atlas box filter only for oversized frames reached by a pick ray.
    private Dictionary<WadTexture, ImageC>? _resizedSpriteFrames;

    internal ImageC GetSpriteImage(WadTexture texture)
    {
        var source = texture.Image;

        if (source.Width <= _regionLimit && source.Height <= _regionLimit)
            return source;

        _resizedSpriteFrames ??= [];

        if (!_resizedSpriteFrames.TryGetValue(texture, out var image))
        {
            image = ImageC.Resize(source, Math.Min(source.Width, _regionLimit), Math.Min(source.Height, _regionLimit));
            _resizedSpriteFrames.Add(texture, image);
        }

        return image;
    }

    internal bool HasPicture(SpriteInstance sprite) => TryGetSpriteFrame(sprite, out _, out _, out _, out _);

    internal bool TryGetSpriteFrame(SpriteInstance sprite, out WadSprite frame, out Vector2 uvMin, out Vector2 uvMax, out int layer)
    {
        if (sprite.Sequence >= 0 && SpriteSequences is not null &&
            SpriteSequences.TryGetValue(new WadSpriteSequenceId((uint)sprite.Sequence), out var sequence) &&
            TryGetSpriteFrameUv(sequence, sprite.Frame, out uvMin, out uvMax, out layer))
        {
            frame = sequence.Sprites[sprite.Frame];
            return true;
        }

        frame = default;
        uvMin = uvMax = default;
        layer = 0;
        return false;
    }

    /// <summary>
    /// Resolves the (layer + UV rectangle) of a TR1 / TR2 sprite frame inside
    /// the atlas. Returns false when the frame's texture wasn't packed --
    /// typically because the level isn't TR1 / TR2.
    /// </summary>
    public bool TryGetSpriteFrameUv(TombLib.Wad.WadSpriteSequence sequence, int frame,
                                    out Vector2 uvMin, out Vector2 uvMax, out int layer)
    {
        uvMin = uvMax = default;
        layer = 0;
        if (sequence == null || frame < 0 || frame >= sequence.Sprites.Count) return false;
        var tex = sequence.Sprites[frame].Texture;
        if (tex?.Image == null || tex.Image.Width <= 0 || tex.Image.Height <= 0) return false;

        var key = new TexRegion(tex, 0, 0, tex.Image.Width, tex.Image.Height);
        if (!_regions.TryGetValue(key, out var entry)) return false;

        // Sample from the first to the last texel center, including downscaled frames.
        var origin = new Vector2(entry.Origin.X, entry.Origin.Y);
        var extent = new Vector2(tex.Image.Width, tex.Image.Height) * entry.Scale;
        var inset = new Vector2(0.5f);
        var inverseSize = new Vector2(1.0f / Size.X, 1.0f / Size.Y);
        uvMin = (origin + inset) * inverseSize;
        uvMax = (origin + extent - inset) * inverseSize;
        layer = entry.Layer;
        return true;
    }

    /// <summary>
    /// Export the current GPU layers, including edits, as PNGs and return the first path.
    /// </summary>
    public string Dump(string directory)
    {
        Directory.CreateDirectory(directory);
        var image = ImageC.CreateNew(Size.X, Size.Y);

        for (int layer = 0; layer < LayerCount; layer++)
        {
            _device.ReadTextureLayer(Texture, layer, image.ToByteArray());
            image.SaveToFile(Path.Combine(directory, $"LevelAtlas{layer}.png"));
        }

        return Path.Combine(directory, "LevelAtlas0.png");
    }

    public void Dispose()
    {
        if (PointSampler.IsValid)
            _device.Destroy(PointSampler);

        if (Sampler.IsValid) _device.Destroy(Sampler);
        if (Texture.IsValid) _device.Destroy(Texture);
    }

    /// <summary>
    /// Maps a single textured face's source texcoords to atlas UVs + the
    /// array layer the face's region lives in. Created by
    /// <see cref="TextureAtlas.MapFace(Texture, ReadOnlySpan{Vector2})"/> -- one
    /// per face -- then <see cref="Map"/> is called for each of the face's
    /// vertices. <see cref="Layer"/> is the same for every vertex of the face
    /// and goes into the per-vertex layer attribute.
    /// </summary>
    public readonly struct FaceUvMapper
    {
        private readonly Vector2 _atlasOrigin;
        private readonly Vector2 _sourceStart;
        private readonly Vector2 _invAtlasSize;
        private readonly Vector2 _scale;
        private readonly Vector2 _fallbackUv;
        private readonly bool    _valid;
        public  readonly int     Layer;

        internal FaceUvMapper(VectorInt2 atlasOrigin, VectorInt2 sourceStart, VectorInt2 atlasSize, int layer, Vector2 scale)
        {
            _scale = scale;
            _atlasOrigin  = new Vector2(atlasOrigin.X, atlasOrigin.Y);
            _sourceStart  = new Vector2(sourceStart.X, sourceStart.Y);
            _invAtlasSize = new Vector2(1f / atlasSize.X, 1f / atlasSize.Y);
            _fallbackUv   = default;
            _valid        = true;
            Layer         = layer;
        }

        internal FaceUvMapper(Vector2 fallbackUv, int layer)
        {
            _atlasOrigin  = default;
            _sourceStart  = default;
            _invAtlasSize = default;
            _fallbackUv   = fallbackUv;
            _valid        = false;
            Layer         = layer;
        }

        public Vector2 Map(Vector2 sourcePixelCoord)
            => _valid
               ? (_atlasOrigin + (sourcePixelCoord - _sourceStart) * _scale) * _invAtlasSize
               : _fallbackUv;
    }
}
