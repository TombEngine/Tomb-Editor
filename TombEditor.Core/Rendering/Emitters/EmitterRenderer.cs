using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Runtime.CompilerServices;
using TombEditor.Rendering.Particles;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Rendering.Emitters;

/// <summary>Draws the flames, the smoke, the waterfalls and the flies of the emitters of a level as its game shows them. The objects themselves are drawn elsewhere, and only they can be picked.</summary>
internal sealed class EmitterRenderer : IDisposable
{
    private enum Blend
    {
        Cover,
        Add,
        Darken
    }

    // From this distance on, a fire has no smoke, whose particles are never brighter than this.
    private const float SimpleDistance = 16.0f * Level.SectorSizeUnit;
    private const float SmokeBrightness = 33.0f / 255.0f;

    // An effect that has less of its light left, far away or in the fog, does not take the place of the model any more. Both are there then, so the object is never gone.
    private const float ModelBrightness = 0.5f;

    // From this distance on, the flies are so small that a picture often has none of them.
    private const float FliesDistance = 16.0f * Level.SectorSizeUnit;

    /// <summary>Pictures that follow each other and are drawn in the same way.</summary>
    /// <param name="Blend">How they change what is behind them.</param>
    /// <param name="Copies">How often they are drawn over each other.</param>
    /// <param name="First">The first picture.</param>
    /// <param name="Count">The number of pictures.</param>
    private readonly record struct Batch(Blend Blend, int Copies, int First, int Count);

    private readonly IRhiDevice _device;
    private readonly SpriteQuadBuffer _quads;
    private readonly PipelineHandle _cover;
    private readonly PipelineHandle _add;
    private readonly PipelineHandle _darken;

    private readonly VisibleEmitters _visible = new();
    private readonly EmitterPictures _pictures = new();
    private readonly List<Batch> _batches = [];

    private EmitterSprites? _sprites;
    private int _quadCount;

    // The camera of the frame: the matrix, the size of the viewport, and the pixels of one unit at the distance 1.
    private Matrix4x4 _viewProjection;
    private Size _viewport;
    private Vector2 _scale;

    /// <summary>Makes the pass.</summary>
    /// <param name="device">The graphics device.</param>
    public EmitterRenderer(IRhiDevice device)
    {
        _device = device;
        _quads = new SpriteQuadBuffer(device, "Emitter");
        _cover = SpriteQuadBuffer.CreatePipeline(device, BlendState.AlphaBlend, "EmitterPipeline");
        _add = SpriteQuadBuffer.CreatePipeline(device, BlendState.Additive, "EmitterAdditivePipeline");

        var darken = new BlendState(true, BlendFactor.Zero, BlendFactor.OneMinusSrcColor, BlendOp.Add, BlendFactor.Zero, BlendFactor.One, BlendOp.Add);
        _darken = SpriteQuadBuffer.CreatePipeline(device, darken, "EmitterDarkeningPipeline");
    }

    /// <summary>Forgets the places of the sprites, because the atlas is another one.</summary>
    public void ForgetSprites()
        => _sprites = null;

    /// <summary>Forgets how far the drops of the waterfalls fall, because a room, a portal or an object changed.</summary>
    public void ForgetFalls()
        => _visible.ForgetFalls();

    /// <summary>Puts the sprites of a level into its atlas, unless they are there. The atlas can get another texture.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="atlas">The atlas of the level.</param>
    public void Prepare(LevelSettings settings, TextureAtlas atlas)
        => _sprites ??= new EmitterSprites(settings, atlas);

    /// <summary>Finds the emitters of a frame, before its objects are drawn. The sprites are in the atlas (<see cref="Prepare"/>).</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="rooms">The rooms that the view shows. An emitter outside of the view can blow into it.</param>
    /// <param name="hiddenModels">Gets the emitters whose effect takes the place of the model, which no game draws. An effect that pauses counts as shown, or the model would blink.</param>
    public void Find(in RenderScene scene, ReadOnlySpan<Room> rooms, HiddenModels hiddenModels)
    {
        _visible.Clear();

        if (!scene.ShowParticleEffects || _sprites is null or { IsEmpty: true } || scene.ViewportSize.Width <= 0 || scene.ViewportSize.Height <= 0)
            return;

        SetCamera(scene);
        EmitterStyle style = scene.Level.Settings.Engine.Objects.Emitters.Style;
        IReadOnlyList<VisibleEmitters.Emitter> emitters = _visible.Find(rooms, scene.Level.Settings.Engine.Objects.Emitters, scene.ViewProjection, scene.Camera.GetPosition(), scene.HideHiddenRooms);

        for (int index = 0; index < emitters.Count; index++)
        {
            VisibleEmitters.Emitter emitter = emitters[index];

            if (GetBrightness(emitter, scene) >= ModelBrightness && CanBeSeen(emitter, style))
                hiddenModels.Add(emitter.Moveable);
        }
    }

    /// <summary>Draws the emitters of the frame (<see cref="Find"/>).</summary>
    /// <param name="commands">The commands of the frame.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="atlas">The atlas of the level.</param>
    /// <returns>The time (<see cref="RenderScene.AnimationTime"/>) of the next picture, or <see langword="null"/> when nothing moves. An emitter that shows nothing for a while still has a next picture.</returns>
    public TimeSpan? Draw(ICommandList commands, in RenderScene scene, TextureAtlas atlas)
    {
        IReadOnlyList<VisibleEmitters.Emitter> emitters = _visible.Emitters;

        if (emitters.Count == 0)
            return null;

        EmitterStyle style = scene.Level.Settings.Engine.Objects.Emitters.Style;
        int? tick = scene.AnimationTime is { } time ? EmitterParticles.GetTick(time) : null;

        _batches.Clear();
        _pictures.Start(_sprites!, style, tick, GetShareOfWater(emitters), _viewProjection);
        _quadCount = 0;

        bool isActive = false;

        for (int index = emitters.Count - 1; index >= 0; index--)
            isActive |= TryAdd(emitters[index], style, tick, scene);

        // Between two frames, only the falls of the waterfalls hold the level, until they are forgotten (ForgetFalls).
        _visible.Clear();

        if (_quadCount > 0)
        {
            _quads.Upload(commands, _quadCount, _viewport, atlas, scene.BilinearFilter);
            DrawBatches(commands);
        }

        return isActive && tick is { } current ? EmitterParticles.GetStart(current + 1) : null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _quads.Dispose();
        _device.Destroy(_cover);
        _device.Destroy(_add);
        _device.Destroy(_darken);
    }

    // Many waterfalls get thinner, so that together they have no more particles than the game.
    private static float GetShareOfWater(IReadOnlyList<VisibleEmitters.Emitter> emitters)
    {
        float count = 0.0f;

        for (int index = 0; index < emitters.Count; index++)
        {
            if (emitters[index] is { Fall: { } fall })
                count += WaterfallParticles.GetCount(fall.Waterfall.Width, fall.Deepest);
        }

        return MathF.Min(WaterfallParticles.MaxParticles / MathF.Max(count, 1.0f), 1.0f);
    }

    private void SetCamera(in RenderScene scene)
    {
        Matrix4x4 matrix = scene.ViewProjection;
        _viewProjection = matrix;
        _viewport = scene.ViewportSize;

        _scale = new Vector2(new Vector3(matrix.M11, matrix.M21, matrix.M31).Length() * _viewport.Width, new Vector3(matrix.M12, matrix.M22, matrix.M32).Length() * _viewport.Height) / 2.0f;
    }

    // Adds what an emitter shows now, and tells whether it can show something at any time.
    private bool TryAdd(in VisibleEmitters.Emitter emitter, EmitterStyle style, int? tick, in RenderScene scene)
    {
        float brightness = GetBrightness(emitter, scene);

        if (brightness <= 0.0f)
            return false;

        Vector4 center = Vector4.Transform(new Vector4(emitter.Center, 1.0f), _viewProjection);
        int first = _quadCount;

        if (emitter.Look.Effect == EmitterEffect.FlameSprite)
        {
            AddFlame(center, tick ?? 0, brightness);
            AddBatch(Blend.Cover, 1, first);
            return true;
        }

        EmitterTint? tint = GetTint(emitter, style);
        ReadOnlySpan<EmitterPictures.Picture> pictures = _pictures.Get(emitter.Look, emitter.Fall, RuntimeHelpers.GetHashCode(emitter.Moveable));
        _quads.Reserve(_quadCount + pictures.Length);

        bool isSimple = emitter.Distance >= SimpleDistance;

        foreach (ref readonly EmitterPictures.Picture picture in pictures)
        {
            if (!isSimple || !picture.Particle.IsOfFire || picture.Particle.Color.X > SmokeBrightness)
                AddPicture(picture, center, emitter.Look.Size, brightness, tint);
        }

        // The games of the fourth generation draw their fires twice.
        int copies = emitter.Look.Effect == EmitterEffect.Fire && style is EmitterStyle.Tr4 or EmitterStyle.Tr5 ? 2 : 1;
        AddBatch(emitter.Look.Effect is EmitterEffect.BlackSmoke or EmitterEffect.DarkFlies ? Blend.Darken : Blend.Add, copies, first);
        return true;
    }

    private static EmitterTint? GetTint(in VisibleEmitters.Emitter emitter, EmitterStyle style)
        => style == EmitterStyle.TombEngine ? EmitterTint.Of(emitter.Moveable, emitter.Look.Effect) : null;

    // Tells whether an effect that has its light also shows on the screen, which one that is colored black or is very small does not.
    private static bool CanBeSeen(in VisibleEmitters.Emitter emitter, EmitterStyle style)
    {
        switch (emitter.Look.Effect)
        {
            case EmitterEffect.Fireflies:
                return emitter.Distance < FliesDistance && !EmitterTint.IsBlack(emitter.Look.Color);

            case EmitterEffect.DarkFlies:
                return emitter.Distance < FliesDistance;

            case EmitterEffect.Waterfall:
                return !EmitterTint.IsBlack(emitter.Look.Color);
        }

        if (GetTint(emitter, style) is not { } tint)
            return true;

        // From this distance on, a fire has no smoke, which would show whatever the color is. A jet has such a fire in its pauses.
        bool isFireWithoutSmoke = emitter.Look.Effect is EmitterEffect.Fire or EmitterEffect.FlameJet && emitter.Distance >= SimpleDistance;

        return !(isFireWithoutSmoke ? EmitterTint.IsDark(tint.Color) : EmitterTint.IsBlack(tint.Color));
    }

    // How much of its light an emitter has in the frame, or 0 when it shows nothing.
    private float GetBrightness(in VisibleEmitters.Emitter emitter, in RenderScene scene)
    {
        if (!_sprites!.CanShow(emitter.Look))
            return 0.0f;

        if (scene.Fog is not { } fog)
            return emitter.Brightness;

        // The fog behind a flame has its color already, so nothing is added.
        Vector3 light = Vector3.One;
        fog.ShadeSprite(ref light, emitter.Center, scene.Camera.GetPosition(), Vector4.Transform(new Vector4(emitter.Center, 1.0f), _viewProjection).W);
        return emitter.Brightness * light.X;
    }

    private void AddPicture(in EmitterPictures.Picture picture, Vector4 center, float size, float brightness, in EmitterTint? tint)
    {
        Vector4 clip = center + (picture.Offset * size);

        if (!TryProject(clip, out Vector3 middle))
            return;

        Vector2 half = new Vector2(picture.Particle.Width, picture.Particle.Height) * size / 2.0f * _scale / clip.W;
        Vector2 right = new Vector2(picture.Axis.X, picture.Axis.Y) * half.X;
        Vector2 down = new Vector2(-picture.Axis.Y, picture.Axis.X) * half.Y;
        Vector2 reach = Vector2.Abs(right) + Vector2.Abs(down);

        if (IsOutside(middle, reach))
            return;

        Vector3 color = tint is { } own ? own.Apply(picture.Particle.Color, picture.Particle.IsOfFire) : picture.Particle.Color;
        AddQuad(picture.Frame, SpriteVertex.Pack(new Vector4(color * brightness, 1.0f)), middle, -right - down, right - down);
    }

    // A flame of the first games is one sprite, whose edges the wad gives.
    private void AddFlame(Vector4 center, int tick, float brightness)
    {
        if (!_sprites!.TryGetFlame(tick, out EmitterSprites.Frame frame) || !TryProject(center, out Vector3 place))
            return;

        Vector2 scale = _scale / center.W;
        var start = new Vector2(-frame.Alignment.X1, frame.Alignment.Y0);
        var end = new Vector2(-frame.Alignment.X0, frame.Alignment.Y1);
        Vector2 half = (end - start) / 2.0f * scale;
        var middle = new Vector3(new Vector2(place.X, place.Y) + ((start + end) / 2.0f * scale), place.Z);

        if (IsOutside(middle, Vector2.Abs(half)))
            return;

        _quads.Reserve(_quadCount + 1);
        AddQuad(frame, SpriteVertex.Pack(new Vector4(1.0f, 1.0f, 1.0f, brightness)), middle, -half, new Vector2(half.X, -half.Y));
    }

    // Projects a place to its pixel and its depth, unless it is behind the camera or too close to it.
    private bool TryProject(Vector4 clip, out Vector3 pixel)
    {
        pixel = default;

        if (clip.W <= 1.0f || clip.Z < 0.0f || clip.Z >= clip.W)
            return false;

        Vector3 place = new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
        pixel = new Vector3((place.X + 1.0f) * _viewport.Width / 2.0f, (1.0f - place.Y) * _viewport.Height / 2.0f, place.Z);
        return true;
    }

    private bool IsOutside(Vector3 middle, Vector2 reach)
        => middle.X + reach.X <= 0.0f || middle.X - reach.X >= _viewport.Width || middle.Y + reach.Y <= 0.0f || middle.Y - reach.Y >= _viewport.Height;

    private void AddQuad(in EmitterSprites.Frame frame, uint color, Vector3 middle, Vector2 topLeft, Vector2 topRight)
    {
        var corner = new SpriteVertex { Position = middle + new Vector3(topLeft, 0.0f), Uv = frame.UvMin, Color = color, Layer = frame.Layer };

        _quads.Set(_quadCount++, corner,
            corner with { Position = middle + new Vector3(topRight, 0.0f), Uv = new Vector2(frame.UvMax.X, frame.UvMin.Y) },
            corner with { Position = middle - new Vector3(topLeft, 0.0f), Uv = frame.UvMax },
            corner with { Position = middle - new Vector3(topRight, 0.0f), Uv = new Vector2(frame.UvMin.X, frame.UvMax.Y) });
    }

    private void AddBatch(Blend blend, int copies, int first)
    {
        int count = _quadCount - first;

        if (count == 0)
            return;

        if (_batches.Count > 0 && _batches[^1] is var last && last.Blend == blend && last.Copies == copies)
            _batches[^1] = last with { Count = last.Count + count };
        else
            _batches.Add(new Batch(blend, copies, first, count));
    }

    private void DrawBatches(ICommandList commands)
    {
        foreach (Batch batch in _batches)
        {
            _quads.Bind(commands, batch.Blend switch { Blend.Add => _add, Blend.Darken => _darken, _ => _cover });

            for (int copy = 0; copy < batch.Copies; copy++)
                SpriteQuadBuffer.Draw(commands, batch.First, batch.Count);
        }
    }
}
