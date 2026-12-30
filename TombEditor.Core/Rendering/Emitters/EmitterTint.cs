using System;
using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rendering.Emitters;

/// <summary>The color that an object of Tomb Engine gives to its flames and its steam.</summary>
/// <param name="Effect">What the emitter shows.</param>
/// <param name="Color">The color as the engine reads it, where one half leaves everything as it is.</param>
internal readonly record struct EmitterTint(EmitterEffect Effect, Vector3 Color)
{
    // Less than this of the color of a particle cannot be told from none.
    private const float LeastColor = 0.05f;

    // A dark tint takes more from the flames of a plain fire than from other particles (Apply).
    private const float LeastFireColor = 0.3f;

    /// <summary>Tells whether a color takes nearly all light from the particles.</summary>
    /// <param name="color">The color as the engine reads it, where one half leaves everything as it is.</param>
    public static bool IsBlack(Vector3 color)
        => MathF.Max(color.X, MathF.Max(color.Y, color.Z)) < LeastColor;

    /// <summary>Tells whether a color can take nearly all light from the flames of a plain fire. Its smoke stays as it is.</summary>
    /// <param name="color">The color as the engine reads it, where one half leaves everything as it is.</param>
    public static bool IsBlackForFire(Vector3 color)
        => MathF.Max(color.X, MathF.Max(color.Y, color.Z)) < LeastFireColor;

    /// <summary>Finds the tint of an emitter.</summary>
    /// <param name="moveable">The object.</param>
    /// <param name="effect">What it shows.</param>
    /// <returns>The tint, or <see langword="null"/> when the particles keep their colors.</returns>
    public static EmitterTint? Of(MoveableInstance moveable, EmitterEffect effect)
        => effect switch
        {
            EmitterEffect.Steam => new EmitterTint(effect, moveable.Color / 2.0f),
            EmitterEffect.Fire or EmitterEffect.FlameJet when moveable.Color != Vector3.One => new EmitterTint(effect, moveable.Color / 2.0f),
            _ => null
        };

    /// <summary>Changes the color of a particle.</summary>
    /// <param name="color">The color.</param>
    /// <param name="isOfFire">Whether the particle belongs to a plain fire, such as the small one that a jet leaves in its pauses.</param>
    public Vector3 Apply(Vector3 color, bool isOfFire)
    {
        if (Effect == EmitterEffect.Steam)
            return color * Color;

        float brightest = MathF.Max(color.X, MathF.Max(color.Y, color.Z));

        if (!isOfFire)
            return Color * brightest;

        // The more colorful a particle is, the more of its color gets lost. The smoke of a fire stays as it is.
        float darkest = MathF.Min(color.X, MathF.Min(color.Y, color.Z));
        float share = brightest > 0.0f ? (brightest - darkest) / brightest * 1.5f : 0.0f;
        return Vector3.Lerp(color, Color * color.GetLuma(), share);
    }
}
