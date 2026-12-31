using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Wad;

namespace TombEditor.Rendering;

/// <summary>
/// Screen-space pass for <see cref="SpriteInstance"/> objects, in the engines
/// whose level data carries placed sprites (TR1 to TR3 and their TRX versions). Each instance's
/// world position is projected to viewport pixels here on the CPU; the GPU
/// renders a distance-scaled quad at the projected anchor with the WAD
/// sprite's <c>Alignment</c> rectangle and samples the level atlas at the
/// frame's precomputed UVs. In the other engines the atlas has no sprite frames,
/// so the renderer is effectively a no-op there.
/// </summary>
internal sealed class SpriteRenderer : IDisposable
{
    private readonly IRhiDevice     _device;
    private readonly PipelineHandle _pipeline;
    private readonly SpriteQuadBuffer _quads;

    private readonly List<ProjectedSprite> _sprites = [];
    private int _nextSprite;

    // Scene edits can arrive after this frame was drawn and before the next composition tick.
    private readonly Dictionary<SpriteInstance, (Vector3 Center, WadSprite Frame)> _displayed = new(ReferenceEqualityComparer.Instance);
    private Size _viewport;
    private bool _bilinear;

    private readonly record struct ProjectedSprite(
        Vector4 Bounds, Vector2 UvMin, Vector2 UvMax, uint Tint, uint Fog, uint Layer, float Depth, int Order);

    public SpriteRenderer(IRhiDevice device)
    {
        _device = device;
        _pipeline = SpriteQuadBuffer.CreatePipeline(device, BlendState.AlphaBlend, "SpritePipeline");
        _quads = new SpriteQuadBuffer(device, "Sprite");
    }

    internal void ClearDisplayedSprites() => _displayed.Clear();

    internal bool IsDisplayed(SpriteInstance sprite) => _displayed.ContainsKey(sprite);

    internal bool TryPick(SpriteInstance sprite, TextureAtlas atlas, in BillboardProjection projection, Ray ray, Vector3 camera, out float distance)
    {
        distance = 0.0f;

        if (!_displayed.TryGetValue(sprite, out var shown) ||
            !projection.TryPickSprite(ray, camera, shown.Center, shown.Frame.Alignment, _viewport, out distance, out var uv))
        {
            return false;
        }

        var image = atlas.GetSpriteImage(shown.Frame.Texture);
        var texel = new Vector2(0.5f) + uv * new Vector2(image.Width - 1, image.Height - 1);
        return image.SampleAlpha(texel, _bilinear) > 0.0f;
    }

    internal bool Prepare(ICommandList cl, ReadOnlySpan<Room> visibleRooms, TextureAtlas atlas, in RenderScene scene)
    {
        var viewport = scene.ViewportSize;

        if (viewport.Width <= 0 || viewport.Height <= 0 || !atlas.HasSpriteSequences)
            return false;

        _viewport = viewport;
        _bilinear = scene.BilinearFilter;
        var camera = scene.Camera.GetPosition();
        var highlighted = scene.HideObjectSelection ? null : scene.Highlighted;
        var selectionTint = scene.SelectionTint;
        uint selRgba = SpriteVertex.Pack(selectionTint);

        CollectSprites(visibleRooms, atlas, scene.ViewProjection, viewport, highlighted, selRgba, camera, scene.LightingMode, scene.Fog);

        if (_sprites.Count == 0)
            return false;

        _quads.Reserve(_sprites.Count);

        Span<ProjectedSprite> sprites = CollectionsMarshal.AsSpan(_sprites);

        for (int index = 0; index < sprites.Length; index++)
            SetQuad(index, sprites[index]);

        _quads.Upload(cl, _sprites.Count, viewport, atlas, scene.BilinearFilter);
        _nextSprite = 0;
        return true;
    }

    internal bool HasSpritesThrough(float depth) => _nextSprite < _sprites.Count && _sprites[_nextSprite].Depth >= depth;

    internal void DrawThrough(ICommandList cl, float depth)
    {
        int first = _nextSprite;

        while (HasSpritesThrough(depth))
            _nextSprite++;

        if (_nextSprite == first)
            return;

        _quads.Bind(cl, _pipeline);
        SpriteQuadBuffer.Draw(cl, first, _nextSprite - first);
    }

    public void Dispose()
    {
        _quads.Dispose();

        if (_pipeline.IsValid)
            _device.Destroy(_pipeline);
    }

    // ============================================================ helpers

    // The color that the game multiplies the picture of a sprite with.
    private static Vector3 ShownTint(SpriteInstance sprite)
        => sprite.Room.Level.Settings.Engine.Objects.RoomSpriteTint switch
        {
            RoomSpriteTint.Color => sprite.Color,
            RoomSpriteTint.Brightness => new Vector3(sprite.Color.GetLuma()),
            _ => Vector3.One
        };

    private void CollectSprites(ReadOnlySpan<Room> rooms,
        TextureAtlas atlas, Matrix4x4 vp, Size viewport, HighlightedObjects? highlighted, uint selRgba, Vector3 camera, bool lighting, SceneFog? fog)
    {
        _sprites.Clear();
        bool needsSort = false;

        for (int r = 0; r < rooms.Length; r++)
        {
            var room = rooms[r];

            if (room is null)
                continue;

            Vector3 wp = room.WorldPos;
            var objects = room.Objects;

            for (int i = 0, count = objects.Count; i < count; i++)
            {
                if (objects[i] is not SpriteInstance sprite ||
                    !atlas.TryGetSpriteFrame(sprite, out var frame, out var uvMin, out var uvMax, out int layer))
                {
                    continue;
                }

                // Project the world position to viewport pixels (top-left origin).
                var center = wp + sprite.Position;

                if (!Project(center, vp, viewport, out Vector2 anchor, out float depth))
                    continue;

                if (depth < 0.0f || depth >= 1.0f)
                    continue;

                var bounds = BillboardProjection.SpriteBounds(camera, center, frame.Alignment, viewport);
                float x0 = anchor.X + bounds.X;
                float y0 = anchor.Y + bounds.Y;
                float x1 = anchor.X + bounds.Z;
                float y1 = anchor.Y + bounds.W;

                if (MathF.Max(x0, x1) <= 0 || MathF.Min(x0, x1) >= viewport.Width ||
                    MathF.Max(y0, y1) <= 0 || MathF.Min(y0, y1) >= viewport.Height)
                {
                    continue;
                }

                uint tint = uint.MaxValue;
                uint addedFog = 0;

                if (highlighted is not null && highlighted.Contains(sprite))
                {
                    tint = selRgba;
                }
                else if (lighting)
                {
                    var light = ShownTint(sprite);

                    if (fog is not null)
                        addedFog = SpriteVertex.Pack(new Vector4(fog.ShadeSprite(ref light, center, camera, GetDepth(center, vp)), 0.0f));

                    tint = SpriteVertex.Pack(new Vector4(light, 1.0f));
                }

                if (!needsSort && _sprites.Count > 0 && depth > _sprites[^1].Depth)
                    needsSort = true;

                _displayed[sprite] = (center, frame);
                _sprites.Add(new ProjectedSprite(new Vector4(x0, y0, x1, y1), uvMin, uvMax, tint, addedFog, (uint)layer, depth, _sprites.Count));
            }
        }

        // Alpha blending reads depth without writing it. Preserve traversal order for ties.
        if (needsSort)
        {
            _sprites.Sort(static (left, right) =>
            {
                int depth = right.Depth.CompareTo(left.Depth);
                return depth != 0 ? depth : left.Order.CompareTo(right.Order);
            });
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private static bool Project(Vector3 world, Matrix4x4 vp, Size viewport, out Vector2 px, out float ndcZ)
    {
        Vector4 clip = Vector4.Transform(new Vector4(world, 1f), vp);
        if (clip.W <= 1e-4f) { px = default; ndcZ = -1f; return false; }
        float inv = 1f / clip.W;
        float ndcX = clip.X * inv;
        float ndcY = clip.Y * inv;
        ndcZ       = clip.Z * inv;
        px = new Vector2((ndcX * 0.5f + 0.5f) * viewport.Width,
                         (0.5f - ndcY * 0.5f) * viewport.Height);
        return true;
    }

    // The distance straight ahead of the camera.
    private static float GetDepth(Vector3 world, in Matrix4x4 viewProjection)
        => Vector4.Transform(new Vector4(world, 1.0f), viewProjection).W;

    private void SetQuad(int index, in ProjectedSprite sprite)
    {
        var bounds = sprite.Bounds;
        var min = sprite.UvMin;
        var max = sprite.UvMax;
        var topLeft = new SpriteVertex { Position = new(bounds.X, bounds.Y, sprite.Depth), Uv = min, Color = sprite.Tint, Layer = sprite.Layer, Fog = sprite.Fog };
        SpriteVertex topRight = topLeft with { Position = new(bounds.Z, bounds.Y, sprite.Depth), Uv = new(max.X, min.Y) };
        SpriteVertex bottomRight = topLeft with { Position = new(bounds.Z, bounds.W, sprite.Depth), Uv = max };
        SpriteVertex bottomLeft = topLeft with { Position = new(bounds.X, bounds.W, sprite.Depth), Uv = new(min.X, max.Y) };

        _quads.Set(index, topLeft, topRight, bottomRight, bottomLeft);
    }
}
