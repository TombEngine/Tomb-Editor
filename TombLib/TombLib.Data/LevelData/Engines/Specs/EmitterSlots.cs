#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>The emitters by engine, as the sources of the engines name them. TRX and TRNG have those of the games that they come from.</summary>
internal static class EmitterSlots
{
    /// <summary>Gets the emitters of Tomb Raider.</summary>
    public static EmitterRules OfTr1 { get; } = OfSprites(emitter: 179, sprites: 178);

    /// <summary>Gets the emitters of Tomb Raider II.</summary>
    public static EmitterRules OfTr2 { get; } = OfSprites(emitter: 253, sprites: 252);

    /// <summary>Gets the emitters of Tomb Raider III.</summary>
    public static EmitterRules OfTr3 { get; } = new()
    {
        Style = EmitterStyle.Tr3,

        // The sprites of the explosions, the splashes and the smoke.
        FireSprites = 296,
        SparkSprites = 296,
        Slots = new Dictionary<uint, EmitterKind>
        {
            [330] = EmitterKind.Flame,
            [331] = EmitterKind.TorchFlame,
            [332] = EmitterKind.FlameGrid,
            [333] = EmitterKind.SideFlame,
            [334] = EmitterKind.WhiteSmoke,
            [335] = EmitterKind.BlackSmoke,
            [336] = EmitterKind.Steam
        }
    };

    /// <summary>Gets the emitters of Tomb Raider: The Last Revelation.</summary>
    public static EmitterRules OfTr4 { get; } = OfDefaultSprites(EmitterStyle.Tr4, sprites: 463, flame: 143, smoke: 380);

    /// <summary>Gets the emitters of Tomb Raider Chronicles.</summary>
    public static EmitterRules OfTr5 { get; } = OfDefaultSprites(EmitterStyle.Tr5, sprites: 458, flame: 121, smoke: 363);

    /// <summary>Gets the emitters of Tomb Engine.</summary>
    public static EmitterRules OfTombEngine { get; } = AddWaterfallAndFireflies(OfDefaultSprites(EmitterStyle.TombEngine, sprites: 1354, flame: 359, smoke: 1020) with { FireSprites = 1360 });

    private static EmitterRules OfSprites(uint emitter, uint sprites) => new()
    {
        Style = EmitterStyle.Sprites,
        FireSprites = sprites,
        SparkSprites = sprites,
        Slots = new Dictionary<uint, EmitterKind> { [emitter] = EmitterKind.Flame }
    };

    private static EmitterRules AddWaterfallAndFireflies(EmitterRules rules) => rules with
    {
        WaterfallSprites = 1378,
        FireflySprites = 1379,
        Slots = rules.Slots.Append(new(1088, EmitterKind.Waterfall)).Append(new(1089, EmitterKind.Fireflies)).ToDictionary()
    };

    // The three flame emitters lie in a row, and so do the three smoke emitters.
    private static EmitterRules OfDefaultSprites(EmitterStyle style, uint sprites, uint flame, uint smoke) => new()
    {
        Style = style,
        FireSprites = sprites,
        SparkSprites = sprites,
        Slots = new Dictionary<uint, EmitterKind>
        {
            [flame] = EmitterKind.Flame,
            [flame + 1] = EmitterKind.TorchFlame,
            [flame + 2] = EmitterKind.FlameGrid,
            [smoke] = EmitterKind.WhiteSmoke,
            [smoke + 1] = EmitterKind.BlackSmoke,
            [smoke + 2] = EmitterKind.Steam
        }
    };
}
