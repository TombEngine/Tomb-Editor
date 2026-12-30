using System;
using TombLib.LevelData.Engines;

namespace TombEditor.Rendering.Particles;

/// <summary>The particles of the fires, by the family of the game.</summary>
internal static class FireRecipes
{
    // A turn has 4096 steps in the games.
    private const float Step = MathF.Tau / 4096.0f;

    /// <summary>The color with which the flames of a jet start.</summary>
    public static readonly ParticleColor Blue = new(new(48.0f, 79.0f), new(48.0f, 79.0f), new(192.0f, 255.0f));

    /// <summary>The color that every flame gets.</summary>
    public static readonly ParticleColor Yellow = new(new(192.0f, 255.0f), new(128.0f, 191.0f), 32.0f);

    private static readonly ParticleColor s_red = new(255.0f, new(48.0f, 79.0f), 48.0f);

    // A light in the middle of the fire that flickers in each tick.
    private static readonly ParticleRecipe s_glowOfTr3 = new()
    {
        Life = 2.0f,
        StartColor = new(new(192.0f, 255.0f), new(128.0f, 191.0f), 64.0f),
        EndColor = new(new(192.0f, 255.0f), new(128.0f, 191.0f), 64.0f),
        Spread = ParticleRange.Around(4.0f),
        Size = new(384.0f, 444.0f),
        IsOfFire = true
    };

    private static readonly ParticleRecipe s_flameOfTr3 = new()
    {
        Interval = 4,
        Life = new(40.0f, 47.0f),
        ColorTicks = new(20.0f, 23.0f),
        FadeTicks = 8,
        StartColor = s_red,
        EndColor = Yellow,
        Spread = ParticleRange.Around(16.0f),
        Drift = ParticleRange.Around(4.0f),
        SideDrag = 5,
        Rise = new(0.5f, 1.0f),
        Lift = new(0.5f, 1.5f),
        MaxRise = new(16.0f, 23.0f),
        Size = new(512.0f, 636.0f),
        EndShare = 1.0f / 16.0f,
        SpinChance = 0.5f,
        Spin = new(16.0f * Step, 31.0f * Step),
        IsOfFire = true
    };

    private static readonly ParticleRecipe s_smokeOfTr3 = new()
    {
        Interval = 4,
        Life = new(57.0f, 72.0f),
        ColorTicks = new(32.0f, 39.0f),
        FadeTicks = 16,
        StartColor = ParticleColor.Gray(0.0f),
        EndColor = ParticleColor.Gray(32.0f),
        Spread = ParticleRange.Around(8.0f),
        Height = new(256.0f, 383.0f),
        Drift = ParticleRange.Around(4.0f),
        SideDrag = 4,
        Rise = new(0.5f, 1.0f),
        Lift = new(0.5f, 1.0f),
        MaxRise = new(8.0f, 15.0f),
        Size = new(512.0f, 1016.0f),
        StartShare = 0.25f,
        SpinChance = 0.5f,
        Spin = new(16.0f * Step, 31.0f * Step),
        IsOfFire = true
    };

    private static readonly ParticleRecipe s_flameOfTr4 = s_flameOfTr3 with
    {
        Life = new(32.0f, 39.0f),
        ColorTicks = new(8.0f, 11.0f),
        Spread = ParticleRange.Around(64.0f),
        Drift = ParticleRange.Around(8.0f),
        Lift = new(1.0f, 2.0f)
    };

    private static readonly ParticleRecipe s_smokeOfTr4 = s_smokeOfTr3 with
    {
        Interval = 8,
        Size = new(512.0f, 1020.0f)
    };

    private static readonly ParticleRecipe s_movingFlame = s_flameOfTr3 with
    {
        Interval = 2,
        SideDrag = 3,
        RiseDrag = 3,
        Size = new(256.0f, 380.0f),
        IsOfFire = false
    };

    private static readonly ParticleRecipe s_gridJetOfTr3 = new()
    {
        Life = new(16.0f, 19.0f),
        ColorTicks = new(5.0f, 8.0f),
        FadeTicks = 6,
        StartColor = Blue,
        EndColor = Yellow,
        Spread = ParticleRange.Around(8.0f),
        Drift = ParticleRange.Around(0.5f),
        SideDrag = 4,
        Rise = new(32.0f, 48.0f),
        RiseDrag = 4,
        Size = new(128.0f, 252.0f),
        EndShare = 0.25f,
        SpinChance = 0.5f,
        Spin = new(16.0f * Step, 31.0f * Step)
    };

    /// <summary>Gets the particles of a fire of Tomb Raider III.</summary>
    public static ParticleRecipe[] OfTr3 { get; } = [s_smokeOfTr3, s_flameOfTr3, s_glowOfTr3];

    /// <summary>Gets the particles of a torch of Tomb Raider III, whose flames come in pairs.</summary>
    public static ParticleRecipe[] TorchOfTr3 { get; } =
    [
        s_smokeOfTr3 with { Interval = 8, Births = 2 },
        s_flameOfTr3 with
        {
            Interval = 8,
            Births = 2,
            Height = 224.0f,
            SideDrag = 3,
            RiseDrag = 3,
            Size = new(256.0f, 380.0f)
        },
        s_glowOfTr3 with { Height = 192.0f, Size = new(128.0f, 188.0f) }
    ];

    /// <summary>Gets the particles of a fire of Tomb Raider IV and V.</summary>
    public static ParticleRecipe[] OfTr4 { get; } =
    [
        s_smokeOfTr4,
        s_flameOfTr4,
        s_glowOfTr3 with
        {
            StartColor = new(new(192.0f, 255.0f), new(96.0f, 159.0f), 64.0f),
            EndColor = new(new(192.0f, 255.0f), new(96.0f, 159.0f), 64.0f),
            Size = new(512.0f, 636.0f)
        }
    ];

    /// <summary>Gets the particles of a fire of Tomb Engine, which move slower and keep their size.</summary>
    public static ParticleRecipe[] OfTombEngine { get; } =
    [
        s_smokeOfTr4 with
        {
            Drift = ParticleRange.Around(2.7f),
            Rise = new(0.33f, 0.67f),
            Lift = new(0.33f, 0.67f),
            MaxRise = new(5.3f, 10.0f),
            Size = new(256.0f, 510.0f),
            StartShare = 1.0f
        },
        s_flameOfTr4 with
        {
            Drift = ParticleRange.Around(5.3f),
            Rise = new(0.33f, 0.67f),
            Lift = new(0.67f, 1.33f),
            MaxRise = new(10.7f, 15.3f),
            Size = new(256.0f, 318.0f),
            EndShare = 1.0f
        },
        s_glowOfTr3 with
        {
            StartColor = new(new(192.0f, 255.0f), new(96.0f, 159.0f), 64.0f),
            EndColor = new(new(192.0f, 255.0f), new(96.0f, 159.0f), 64.0f),
            Size = new(256.0f, 318.0f)
        }
    ];

    /// <summary>Gets the particles of a flame of Tomb Raider IV that creeps along the floor.</summary>
    public static ParticleRecipe[] MovingOfTr4 { get; } = [s_movingFlame with { Life = new(28.0f, 31.0f), ColorTicks = new(8.0f, 11.0f), FadeTicks = 16 }];

    /// <summary>Gets the particles of a flame of Tomb Engine that creeps along the floor.</summary>
    public static ParticleRecipe[] MovingOfTombEngine { get; } = [s_movingFlame];

    /// <summary>Gets one of the small jets that a flame grid sends out.</summary>
    /// <param name="style">The family of the game.</param>
    public static ParticleRecipe GetGridJet(EmitterStyle style)
        => style switch
        {
            EmitterStyle.Tr4 => s_gridJetOfTr3 with { Life = new(28.0f, 31.0f), ColorTicks = new(8.0f, 11.0f), FadeTicks = 16 },
            EmitterStyle.TombEngine => s_gridJetOfTr3 with { Life = new(24.0f, 27.0f) },
            _ => s_gridJetOfTr3
        };
}
