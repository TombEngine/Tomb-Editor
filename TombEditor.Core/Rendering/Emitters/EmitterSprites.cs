using System;
using System.Collections.Generic;
using System.Numerics;
using TombEditor.Rendering.Particles;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad;

namespace TombEditor.Rendering.Emitters;

/// <summary>The sprites of the wads of a level that the effects of its emitters consist of, with their places in the atlas.</summary>
internal sealed class EmitterSprites
{
    /// <summary>A sprite in the atlas.</summary>
    /// <param name="UvMin">The start of both texture axes.</param>
    /// <param name="UvMax">The end of both texture axes.</param>
    /// <param name="Layer">The layer.</param>
    /// <param name="Alignment">Where its edges are around its place, in units of the level.</param>
    internal readonly record struct Frame(Vector2 UvMin, Vector2 UvMax, uint Layer, RectangleInt2 Alignment);

    private readonly EmitterStyle _style;
    private readonly Frame[] _fire;
    private readonly Frame[] _sparks;
    private readonly Frame[] _waterfall;
    private readonly Frame[] _flies;

    /// <summary>Finds the sprites of a level and puts them into the atlas.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="atlas">The atlas of the level.</param>
    public EmitterSprites(LevelSettings settings, TextureAtlas atlas)
    {
        EmitterRules rules = settings.Engine.Objects.Emitters;
        _style = rules.Style;
        _fire = FindFrames(settings, atlas, rules.FireSprites);
        _sparks = rules.SparkSprites == rules.FireSprites ? _fire : FindFrames(settings, atlas, rules.SparkSprites);
        _waterfall = rules.WaterfallSprites is { } waterfall ? FindFrames(settings, atlas, waterfall) : [];
        _flies = rules.FireflySprites is { } flies ? FindFrames(settings, atlas, flies) : [];
    }

    /// <summary>Gets a value indicating whether the wads have none of the sprites.</summary>
    public bool IsEmpty
        => _fire.Length == 0 && _sparks.Length == 0 && _waterfall.Length == 0 && _flies.Length == 0;

    /// <summary>Tells whether an emitter can show something at any time with the sprites that are there.</summary>
    /// <param name="look">What the emitter shows.</param>
    public bool CanShow(in EmitterLook look)
        => look.Effect switch
        {
            EmitterEffect.FlameSprite or EmitterEffect.Fire or EmitterEffect.TorchFire => _fire.Length > 0,

            // A small plain fire burns in the pauses of the jet.
            EmitterEffect.FlameJet when look.Jet is { IsSteady: false } => _fire.Length > 0 || _sparks.Length > 0,
            EmitterEffect.Waterfall => _waterfall.Length > 0,
            EmitterEffect.Fireflies or EmitterEffect.DarkFlies => _flies.Length > 0,
            _ => _sparks.Length > 0
        };

    /// <summary>Gets the picture of a flame that is a sprite as a whole.</summary>
    /// <param name="tick">The time.</param>
    /// <param name="frame">The picture.</param>
    public bool TryGetFlame(int tick, out Frame frame)
        => TryGet(_fire, _fire.Length == 0 ? 0 : tick % _fire.Length, out frame);

    /// <summary>Gets the picture of a particle.</summary>
    /// <param name="effect">What its emitter shows.</param>
    /// <param name="particle">The particle.</param>
    /// <param name="frame">The picture.</param>
    public bool TryGet(EmitterEffect effect, in Particle particle, out Frame frame)
    {
        if (effect == EmitterEffect.Waterfall)
            return TryGet(_waterfall, particle.Picture, out frame);

        if (effect is EmitterEffect.Fireflies or EmitterEffect.DarkFlies)
            return TryGet(_flies, particle.Picture, out frame);

        Frame[] frames = particle.IsOfFire ? _fire : _sparks;

        // Tomb Engine plays the pictures of its fire once, and the others take a smaller cloud the darker a particle is.
        int index = _style switch
        {
            EmitterStyle.TombEngine => particle.IsOfFire ? (int)(particle.Age * frames.Length) : 0,
            EmitterStyle.Tr3 => GetBrightness(particle) switch { < 16.0f => 3, < 64.0f => 2, < 96.0f => 1, _ => 0 },
            _ when particle.IsOfFire => GetBrightness(particle) switch { < 24.0f => 2, < 80.0f => 1, _ => 0 },
            _ => 0
        };

        return TryGet(frames, index, out frame);
    }

    private static float GetBrightness(in Particle particle)
        => MathF.Max(particle.Color.X, MathF.Max(particle.Color.Y, particle.Color.Z)) * 255.0f;

    // A wad can have fewer pictures than the game expects.
    private static bool TryGet(Frame[] frames, int index, out Frame frame)
    {
        frame = frames.Length == 0 ? default : frames[Math.Min(index, frames.Length - 1)];
        return frames.Length > 0;
    }

    private static Frame[] FindFrames(LevelSettings settings, TextureAtlas atlas, uint slot)
    {
        var id = new WadSpriteSequenceId(slot);

        foreach (ReferencedWad wad in settings.Wads)
        {
            if (wad.Wad is not null && wad.Wad.SpriteSequences.TryGetValue(id, out WadSpriteSequence? sequence))
                return FindFrames(sequence, atlas);
        }

        return [];
    }

    private static Frame[] FindFrames(WadSpriteSequence sequence, TextureAtlas atlas)
    {
        atlas.IncludeSprites(sequence);
        List<Frame> frames = [];

        for (int index = 0; index < sequence.Sprites.Count; index++)
        {
            if (atlas.TryGetSpriteFrameUv(sequence, index, out Vector2 uvMin, out Vector2 uvMax, out int layer))
                frames.Add(new Frame(uvMin, uvMax, (uint)layer, sequence.Sprites[index].Alignment));
        }

        return [.. frames];
    }
}
