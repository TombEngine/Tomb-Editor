#nullable enable

using System.ComponentModel;
using TombLib.LevelData;

namespace TombEditor.Commands.Spatial;

/// <summary>The movement limits of Lara that an answer was judged by.</summary>
/// <param name="StepHeight">The highest step walked.</param>
/// <param name="ClimbHeight">The highest ledge climbed.</param>
/// <param name="CrawlHeight">The least room crawled through, or <see langword="null"/>.</param>
/// <param name="Headroom">The least room stood in.</param>
/// <param name="SwimHeight">The least room swum through.</param>
/// <param name="SafeDropHeight">The longest harmless fall.</param>
/// <param name="WaterExitHeight">The highest floor above the water climbed out onto.</param>
/// <param name="LandingGap">The longest gap landed on the feet.</param>
/// <param name="GrabGap">The longest gap cleared with a grab.</param>
/// <param name="JumpLandingRise">The highest rise landed on.</param>
/// <param name="JumpGrabRise">The highest rise grabbed.</param>
public sealed record MovementLimits(
    [property: Description("The highest step Lara walks up or down, in world units (256 per click); the engines have 384, so one click is a step and two are a climb.")] int StepHeight,
    [property: Description("The highest ledge Lara climbs from the floor, by pulling up or jumping up and grabbing it, in world units; the engines have seven clicks.")] int ClimbHeight,
    [property: Description("The least room between floor and ceiling that Lara crawls through, in world units, or null when the level is judged without crawling (TR1, TR2, TR1X, TR2X, or a crawl height of 0).")] int? CrawlHeight,
    [property: Description("The least room between floor and ceiling that Lara stands and walks in, in world units; the engines have 762, so three clicks are enough.")] int Headroom,
    [property: Description("The least room in water that Lara swims through, in world units.")] int SwimHeight,
    [property: Description("The longest fall that does not hurt Lara, in world units; ten clicks in the engines.")] int SafeDropHeight,
    [property: Description("The highest floor above the water surface that Lara climbs out onto, in world units; just under two clicks in the engines.")] int WaterExitHeight,
    [property: Description("The longest gap, in sectors, that Lara clears with a running jump and lands on her feet. A setting of the level (rules.get); the default is the builders' rule of thumb of 2.")] float LandingGap,
    [property: Description("The longest gap, in sectors, that Lara clears with a running jump by grabbing the far edge. A setting of the level (rules.get); the default is the builders' rule of thumb of 3, and the exact reach from Lara's animations is slightly longer.")] float GrabGap,
    [property: Description("How much higher than the take-off a floor may be for a running jump to land on it, in world units. A rule of thumb.")] int JumpLandingRise,
    [property: Description("How much higher than the take-off an edge may be for a running jump to grab it, in world units. A rule of thumb.")] int JumpGrabRise)
{
    /// <summary>Describes a movement profile.</summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The limits.</returns>
    internal static MovementLimits Of(MovementProfile profile)
    {
        return new MovementLimits(
            profile.StepHeight,
            profile.ClimbHeight,
            profile.CanCrawl ? profile.CrawlHeight : null,
            profile.Headroom,
            profile.SwimHeight,
            profile.SafeDropHeight,
            profile.WaterExitHeight,
            profile.LandingGap,
            profile.GrabGap,
            profile.JumpLandingRise,
            profile.JumpGrabRise);
    }
}
