#nullable enable

namespace TombLib.LevelData.Lighting;

/// <summary>
/// Tells which settings of a light its type uses: the settings that the lighting panel of the editor lets the user edit for that type. A setting that the type does not use keeps its value and
/// changes nothing, in the editor's light preview and in the compiled level.
/// </summary>
public static class LightTypeTraits
{
    /// <summary>Gets the words for a type of light, as the answers and messages about lights name it.</summary>
    /// <param name="type">The type of the light.</param>
    /// <returns>The words, for example <c>spot light</c> or <c>fog bulb</c>.</returns>
    public static string NameOf(LightType type)
        => type switch
        {
            LightType.Point => "point light",
            LightType.Shadow => "shadow light",
            LightType.Spot => "spot light",
            LightType.Effect => "effect light",
            LightType.Sun => "sun light",
            _ => "fog bulb"
        };

    /// <summary>Tells whether the type has an inner range, the distance of full strength (point, shadow, effect and spot lights).</summary>
    /// <param name="type">The type of the light.</param>
    /// <returns><see langword="true"/> when the type uses the inner range.</returns>
    public static bool HasInnerRange(LightType type)
        => type is LightType.Point or LightType.Shadow or LightType.Effect or LightType.Spot;

    /// <summary>Tells whether the type has an outer range, the distance where it fades out (every type but the sun).</summary>
    /// <param name="type">The type of the light.</param>
    /// <returns><see langword="true"/> when the type uses the outer range.</returns>
    public static bool HasOuterRange(LightType type)
        => type is LightType.Point or LightType.Shadow or LightType.Effect or LightType.FogBulb or LightType.Spot;

    /// <summary>Tells whether the type has the inner and outer angles of a cone (spot lights).</summary>
    /// <param name="type">The type of the light.</param>
    /// <returns><see langword="true"/> when the type uses the angles.</returns>
    public static bool HasConeAngles(LightType type)
        => type is LightType.Spot;

    /// <summary>Tells whether the type shines in a direction (spot and sun lights).</summary>
    /// <param name="type">The type of the light.</param>
    /// <returns><see langword="true"/> when the type uses its rotation as a direction.</returns>
    public static bool HasDirection(LightType type)
        => type is LightType.Spot or LightType.Sun;

    /// <summary>Tells whether the room geometry can block the light when it is baked (point, shadow, spot and sun lights).</summary>
    /// <param name="type">The type of the light.</param>
    /// <returns><see langword="true"/> when the type uses the obstruction setting.</returns>
    public static bool CanBeObstructed(LightType type)
        => type is LightType.Point or LightType.Shadow or LightType.Spot or LightType.Sun;

    /// <summary>
    /// Tells whether the type has the three usage switches: baked into the rooms, lighting moveables in the game, and lighting imported geometry (point, shadow, spot and sun lights).
    /// </summary>
    /// <param name="type">The type of the light.</param>
    /// <returns><see langword="true"/> when the type uses the switches.</returns>
    public static bool HasUsageSwitches(LightType type)
        => type is LightType.Point or LightType.Shadow or LightType.Spot or LightType.Sun;

    /// <summary>Tells whether a light of the type casts dynamic shadows in a game version: point and spot lights, in Tomb Engine only.</summary>
    /// <param name="type">The type of the light.</param>
    /// <param name="version">The game version of the level.</param>
    /// <returns><see langword="true"/> when the type can cast dynamic shadows in that version.</returns>
    public static bool CanCastDynamicShadows(LightType type, TRVersion.Game version)
        => version == TRVersion.Game.TombEngine && type is LightType.Point or LightType.Spot;
}
