using System;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Rendering.Particles;

/// <summary>The particles of the smoke, by the family of the game.</summary>
internal static class SmokeRecipes
{
    private const float Step = MathF.Tau / 4096.0f;

    private static readonly ParticleRecipe s_whiteOfTr3 = new()
    {
        Interval = 4,
        Life = new(96.0f, 111.0f),
        ColorTicks = new(16.0f, 23.0f),
        FadeTicks = 64,
        StartColor = ParticleColor.Gray(0.0f),
        EndColor = ParticleColor.Gray(32.0f),
        Spread = ParticleRange.Around(8.0f),
        Height = ParticleRange.Around(8.0f),
        Drift = ParticleRange.Around(4.0f),
        SideDrag = 4,
        Rise = new(0.5f, 1.0f),
        Lift = new(0.25f, 0.5f),
        MaxRise = new(4.0f, 11.0f),
        Size = new(1024.0f, 1272.0f),
        StartShare = 0.25f,
        Stretch = new(1.2f, 1.4f),
        SpinChance = 0.5f,
        Spin = new(4.0f * Step, 11.0f * Step)
    };

    private static readonly ParticleRecipe s_whiteOfTr4 = new()
    {
        Interval = 4,
        Life = new(28.0f, 35.0f),
        ColorTicks = new(8.0f, 11.0f),
        FadeTicks = 16,
        StartColor = ParticleColor.Gray(0.0f),
        EndColor = ParticleColor.Gray(64.0f),
        Spread = ParticleRange.Around(32.0f),
        Height = ParticleRange.Around(32.0f),
        Drift = ParticleRange.Around(4.0f),
        SideDrag = 3,
        Rise = new(0.5f, 1.0f),
        Lift = new(0.25f, 0.75f),
        MaxRise = new(8.0f, 15.0f),
        Size = new(512.0f, 636.0f),
        StartShare = 0.25f,
        SpinChance = 1.0f,
        Spin = new(8.0f * Step, 15.0f * Step)
    };

    // The smoke of Tomb Engine has no highest speed, since the engine takes the number for the lowest one.
    private static readonly ParticleRecipe s_whiteOfTombEngine = s_whiteOfTr4 with { Rise = new(0.0f, 0.5f), Lift = new(0.47f, 0.75f), MaxRise = float.MaxValue };

    // The game draws a black particle four times in a row. What is left of the picture behind it is the same with one that is as dark as the four.
    private static readonly ParticleRecipe s_blackOfTr3 = s_whiteOfTr3 with { EndColor = ParticleColor.Gray(105.0f) };

    // The game makes the sprite four times as bright before it takes it away from the picture.
    private static readonly ParticleRecipe s_blackOfTr4 = s_whiteOfTr4 with { EndColor = ParticleColor.Gray(255.0f) };

    private static readonly ParticleRecipe s_steamOfTr3 = s_whiteOfTr3 with
    {
        Interval = 8,
        EndColor = ParticleColor.Gray(24.0f),
        Rise = new(0.25f, 0.5f),
        Lift = new(0.125f, 0.25f),
        MaxRise = new(2.0f, 6.0f)
    };

    private static readonly ParticleRecipe s_steamOfTr4 = s_whiteOfTr4 with
    {
        Interval = 8,
        Life = new(44.0f, 51.0f),
        EndColor = ParticleColor.Gray(32.0f),
        Rise = new(0.25f, 0.5f),
        Lift = new(0.125f, 0.375f),
        MaxRise = new(4.0f, 8.0f)
    };

    // The color of this one is that of the object.
    private static readonly ParticleRecipe s_steamOfTombEngine = s_steamOfTr4 with
    {
        EndColor = ParticleColor.Gray(255.0f),
        Rise = new(0.0f, 0.25f),
        Lift = new(0.23f, 0.375f),
        MaxRise = float.MaxValue
    };

    private static readonly ParticleRecipe s_blackOfTombEngine = s_whiteOfTombEngine with { EndColor = ParticleColor.Gray(102.0f) };

    // The jet of a steam rises like white smoke.
    private static readonly ParticleRecipe s_jetOfTr4 = s_whiteOfTr4 with { Life = new(16.0f, 23.0f) };
    private static readonly ParticleRecipe s_jetOfTr5 = s_whiteOfTr4 with { Life = new(8.0f, 15.0f) };
    private static readonly ParticleRecipe s_jetOfTombEngine = s_whiteOfTombEngine with { Life = new(16.0f, 24.0f), Rise = ParticleRange.Around(0.25f) };

    private static readonly ParticleRecipe s_whiteThatDrifts = LetDrift(s_whiteOfTr4);
    private static readonly ParticleRecipe s_blackThatDrifts = LetDrift(s_blackOfTr4);
    private static readonly ParticleRecipe s_steamThatDrifts = LetDrift(s_steamOfTr4);

    /// <summary>Gets the particles of rising smoke.</summary>
    /// <param name="style">The family of the game.</param>
    /// <param name="effect">The kind of the smoke.</param>
    public static ParticleRecipe Get(EmitterStyle style, EmitterEffect effect)
        => (style, effect) switch
        {
            (EmitterStyle.Tr3, EmitterEffect.BlackSmoke) => s_blackOfTr3,
            (EmitterStyle.Tr3, EmitterEffect.Steam) => s_steamOfTr3,
            (EmitterStyle.Tr3, _) => s_whiteOfTr3,
            (EmitterStyle.TombEngine, EmitterEffect.BlackSmoke) => s_blackOfTombEngine,
            (EmitterStyle.TombEngine, EmitterEffect.Steam) => s_steamOfTombEngine,
            (EmitterStyle.TombEngine, _) => s_whiteOfTombEngine,
            (_, EmitterEffect.BlackSmoke) => s_blackOfTr4,
            (_, EmitterEffect.Steam) => s_steamOfTr4,
            _ => s_whiteOfTr4
        };

    /// <summary>Gets how long the particles of a jet of smoke or steam live and how they rise on their way, which is the same for every kind of smoke.</summary>
    /// <param name="style">The family of the game.</param>
    public static ParticleRecipe GetOfJet(EmitterStyle style)
        => style switch
        {
            EmitterStyle.TombEngine => s_jetOfTombEngine,
            EmitterStyle.Tr5 => s_jetOfTr5,
            _ => s_jetOfTr4
        };

    /// <summary>Gets the particles of rising smoke that all drift to the same side (<see cref="EmitterLook.Drift"/>), without the speed of the drift.</summary>
    /// <param name="effect">The kind of the smoke.</param>
    public static ParticleRecipe GetDrifting(EmitterEffect effect)
        => effect switch
        {
            EmitterEffect.BlackSmoke => s_blackThatDrifts,
            EmitterEffect.Steam => s_steamThatDrifts,
            _ => s_whiteThatDrifts
        };

    private static ParticleRecipe LetDrift(ParticleRecipe recipe)
        => recipe with { Drift = 0.0f, SideDrag = 5 };
}
