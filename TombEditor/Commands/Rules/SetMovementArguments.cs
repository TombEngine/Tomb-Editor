#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.Rules;

/// <summary>The arguments of <c>rules.set-movement</c>: the limits that change; a limit that is left out keeps its value.</summary>
/// <param name="StepHeight">The highest step walked.</param>
/// <param name="ClimbHeight">The highest ledge climbed.</param>
/// <param name="CrawlHeight">The least room crawled through.</param>
/// <param name="Headroom">The least room stood in.</param>
/// <param name="SwimHeight">The least room swum through.</param>
/// <param name="SafeDropHeight">The longest harmless fall.</param>
/// <param name="WaterExitHeight">The highest floor above the water climbed out onto.</param>
/// <param name="LandingGap">The longest gap landed on the feet.</param>
/// <param name="GrabGap">The longest gap cleared with a grab.</param>
/// <param name="JumpLandingRise">The highest rise landed on.</param>
/// <param name="JumpGrabRise">The highest rise grabbed.</param>
/// <param name="Crawl">Whether the level is judged with crawling.</param>
public sealed record SetMovementArguments(
    [property: Description("The highest step Lara walks up or down, in world units (256 per click), from 1 to 8192. Engine default 384.")] int? StepHeight = null,
    [property: Description("The highest ledge Lara climbs from the floor, in world units, from the step height to 8192. Engine default 1792 (seven clicks).")] int? ClimbHeight = null,
    [property: Description("The least room that Lara crawls through, in world units, from 0 (she never crawls) to the headroom. Engine default 400. Refused for TR1 and TR2, which have no crawling, and while crawl is off for the level.")] int? CrawlHeight = null,
    [property: Description("The least room that Lara stands and walks in, in world units, from 1 to 8192. Engine default 762. It is also the height of Lara that the sizes of objects are compared with.")] int? Headroom = null,
    [property: Description("The least room in water that Lara swims through, in world units, from 1 to 8192. Engine default 256.")] int? SwimHeight = null,
    [property: Description("The longest fall that does not hurt Lara, in world units, from 0 to 8192. Engine default 2560 (ten clicks).")] int? SafeDropHeight = null,
    [property: Description("The highest floor above the water surface that Lara climbs out onto, in world units, from 0 to 8192. Engine default 511.")] int? WaterExitHeight = null,
    [property: Description("The longest gap, in sectors (fractions allowed, for example 2.5), that Lara clears with a running jump and lands on her feet, from 0 to the grab gap. Builders' default 2.")] float? LandingGap = null,
    [property: Description("The longest gap, in sectors (fractions allowed, for example 3.2 for the reach measured from Lara's animations), that she clears with a running jump by grabbing the far edge, from the landing gap to 8. Builders' default 3.")] float? GrabGap = null,
    [property: Description("How much higher than the take-off a floor may be for a running jump to land on it, in world units, from 0 to the grab rise. Default 256.")] int? JumpLandingRise = null,
    [property: Description("How much higher than the take-off an edge may be for a running jump to grab it, in world units, from the landing rise to 8192. Default 512.")] int? JumpGrabRise = null,
    [property: Description("Whether the level is judged with Lara crawling: the box \"Lara can crawl\" of the level settings. It starts on from TR3 on and off for TR1X and TR2X; true is refused for TR1 and TR2, which have no crawling. Change it only when the user asked for it. In TR1X, TR2X and TR3X a player can turn crawling off, unless enforced_config locks enable_crawling in the game flow.")] bool? Crawl = null);
