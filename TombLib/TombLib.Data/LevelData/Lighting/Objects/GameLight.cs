#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>A light of a room as the game gets it for its objects. Positions are those of the level, with Y up.</summary>
/// <param name="Type">The type.</param>
/// <param name="Position">The position in the level.</param>
/// <param name="Direction">The direction in which a sun or a spotlight shines, and zero for the others.</param>
/// <param name="Color">The color, where 1.0 is white.</param>
/// <param name="Intensity">The intensity without its sign, which no game looks at.</param>
/// <param name="InnerRange">The distance of full strength, in world units.</param>
/// <param name="OuterRange">The distance where the light ends, in world units.</param>
/// <param name="InnerCone">The cosine of the inner angle of a spotlight, and zero for the others.</param>
/// <param name="OuterCone">The cosine of the outer angle of a spotlight, and zero for the others.</param>
/// <param name="IsOfNeighbor">Whether the light is in another room than the object.</param>
public readonly record struct GameLight(LightType Type, Vector3 Position, Vector3 Direction, Vector3 Color, float Intensity, float InnerRange, float OuterRange,
    float InnerCone, float OuterCone, bool IsOfNeighbor)
{
    /// <summary>Gives a light as the level file has it, and <see langword="null"/> when the compiler leaves it out.</summary>
    /// <param name="light">The light, in a room.</param>
    /// <param name="rules">The rules of the engine.</param>
    public static GameLight? Of(LightInstance light, LightRules rules)
    {
        if (!light.Enabled || !light.IsDynamicallyUsed || !rules.LightsMoveables(light.Type) || light.Intensity == 0.0f || light.Color == Vector3.Zero)
            return null;

        float intensity = MathF.Abs(light.Intensity);

        if (rules.MaxFileIntensity is { } highest)
            intensity = MathF.Min(intensity, highest / (float)LightRules.FileIntensityOfOne);

        // Most lights have no direction, and this runs for every light in each frame.
        bool hasCone = light.Type == LightType.Spot;
        Vector3 direction = hasCone || light.Type == LightType.Sun ? light.GetDirection() : Vector3.Zero;

        return new GameLight(light.Type, light.Room.WorldPos + light.Position, direction, light.Color, intensity, light.InnerRange * Level.SectorSizeUnit, light.OuterRange * Level.SectorSizeUnit,
            hasCone ? ConeOf(light.InnerAngle) : 0.0f, hasCone ? ConeOf(light.OuterAngle) : 0.0f, IsOfNeighbor: false);
    }

    /// <summary>Gives the share of the light at a distance: all of it up to the inner range, and none from the outer range on.</summary>
    /// <param name="distance">The distance from the light.</param>
    public float FadeFromInnerRange(float distance)
        => Fade(distance, InnerRange, OuterRange);

    /// <summary>Gives the share of the light at a distance when it fades from the light itself to the outer range.</summary>
    /// <param name="distance">The distance from the light.</param>
    public float FadeFromCenter(float distance)
        => Fade(distance, 0.0f, OuterRange);

    /// <summary>Gives the cosine of the angle between the direction of a spotlight and the way from it to a point.</summary>
    /// <param name="point">The point.</param>
    public float CosineTo(Vector3 point)
        => Vector3.Dot(DirectionBetween(Position, point), Direction);

    /// <summary>Gives the direction from one point to another, and none when they are the same.</summary>
    /// <param name="from">The first point.</param>
    /// <param name="to">The second point.</param>
    public static Vector3 DirectionBetween(Vector3 from, Vector3 to)
        => from == to ? Vector3.Zero : Vector3.Normalize(to - from);

    private static float Fade(float distance, float full, float none)
    {
        if (distance >= none)
            return 0.0f;

        return distance <= full ? 1.0f : (none - distance) / (none - full);
    }

    private static float ConeOf(float angle)
        => MathF.Cos(angle * (MathF.PI / 180.0f));
}
