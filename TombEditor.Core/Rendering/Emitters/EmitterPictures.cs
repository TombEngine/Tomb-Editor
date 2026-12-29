using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using TombEditor.Rendering.Particles;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Rendering.Emitters;

/// <summary>The particles of the emitters of one frame with their sprites. Emitters that look alike share them, so that many cost little more than a few.</summary>
internal sealed class EmitterPictures
{
    // The number of different looks that the emitters with the same effect have at a time. A person does not notice that some of them flicker alike.
    private const int Variants = 8;

    /// <summary>A particle whose sprite and projection are known.</summary>
    /// <param name="Particle">The particle of an emitter with the size 1.</param>
    /// <param name="Frame">The sprite.</param>
    /// <param name="Offset">The way from the emitter to the particle in the projection of the camera.</param>
    /// <param name="Axis">The direction of the first axis of the sprite on the screen.</param>
    internal readonly record struct Picture(Particle Particle, EmitterSprites.Frame Frame, Vector4 Offset, Vector2 Axis);

    private readonly List<Particle> _particles = [];
    private readonly List<Picture> _own = [];
    private readonly List<Picture>[] _shared = CreateLists();

    private EmitterSprites _sprites = null!;
    private EmitterStyle _style;
    private int? _tick;
    private float _shareOfWater;
    private Matrix4x4 _viewProjection;

    /// <summary>Starts a frame.</summary>
    /// <param name="sprites">The sprites of the level.</param>
    /// <param name="style">The family of the game.</param>
    /// <param name="tick">The time, or <see langword="null"/> for a typical moment.</param>
    /// <param name="shareOfWater">The part of the drops that each waterfall shows (<see cref="WaterfallParticles.MaxParticles"/>).</param>
    /// <param name="viewProjection">The matrix of the camera.</param>
    public void Start(EmitterSprites sprites, EmitterStyle style, int? tick, float shareOfWater, in Matrix4x4 viewProjection)
    {
        _sprites = sprites;
        _style = style;
        _tick = tick;
        _shareOfWater = shareOfWater;
        _viewProjection = viewProjection;

        foreach (List<Picture> pictures in _shared)
            pictures.Clear();
    }

    /// <summary>Gets the particles of an emitter without its size (<see cref="EmitterLook.Size"/>).</summary>
    /// <param name="look">What the emitter shows.</param>
    /// <param name="fall">How far the drops fall, when it is a waterfall.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    /// <returns>The particles, which are good until the next call.</returns>
    public ReadOnlySpan<Picture> Get(in EmitterLook look, WaterfallFall? fall, int seed)
    {
        // Each jet has a direction and a rhythm of its own, and smoke that drifts a direction too. A waterfall and a swarm of flies have a size and a color of their own.
        List<Picture> pictures = _own;

        if (look.Jet is not null || look.Drift != Vector3.Zero || look.Effect is EmitterEffect.Waterfall or EmitterEffect.Fireflies or EmitterEffect.DarkFlies)
        {
            pictures.Clear();
        }
        else
        {
            seed = (int)((uint)seed % Variants);
            pictures = _shared[((int)look.Effect * Variants) + seed];
        }

        if (pictures.Count == 0)
            Fill(pictures, look with { Size = 1.0f }, fall, seed);

        return CollectionsMarshal.AsSpan(pictures);
    }

    private void Fill(List<Picture> pictures, in EmitterLook look, WaterfallFall? fall, int seed)
    {
        _particles.Clear();

        if (fall is not null)
            WaterfallParticles.AddTo(_particles, look, fall.Depths, fall.Deepest, _shareOfWater, _tick ?? EmitterParticles.TypicalTick, seed);
        else
            EmitterParticles.AddTo(_particles, _style, look, _tick, seed);

        foreach (ref readonly Particle particle in CollectionsMarshal.AsSpan(_particles))
        {
            if (!_sprites.TryGet(look.Effect, particle, out EmitterSprites.Frame frame))
                continue;

            (float sin, float cos) = particle.Angle == 0.0f ? (0.0f, 1.0f) : MathF.SinCos(particle.Angle);
            pictures.Add(new Picture(particle, frame, Vector4.Transform(new Vector4(particle.Position, 0.0f), _viewProjection), new Vector2(cos, sin)));
        }
    }

    private static List<Picture>[] CreateLists()
    {
        var lists = new List<Picture>[Enum.GetValues<EmitterEffect>().Length * Variants];

        for (int index = 0; index < lists.Length; index++)
            lists[index] = [];

        return lists;
    }
}
