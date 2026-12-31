using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Lighting.Fog;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// The fog of the games in plain steps, to compare the shaders with. It is written after the sources of the engines and not after the shaders: what is a formula there is counted here.
/// </summary>
internal static class FogReference
{
    /// <summary>A point of a face, with colors from 0 to 1 and more.</summary>
    /// <param name="Texel">The color of the texture.</param>
    /// <param name="Light">The light on it.</param>
    /// <param name="IsAdditive">Whether the face adds its texture to what is behind it.</param>
    internal readonly record struct Surface(Vector3 Texel, float Light, bool IsAdditive = false);

    /// <summary>Gives the color of a point in the picture.</summary>
    /// <param name="version">The engine.</param>
    /// <param name="surface">The surface at the point.</param>
    /// <param name="point">The point in the world.</param>
    /// <param name="eye">The place of the camera.</param>
    /// <param name="depth">The distance straight ahead.</param>
    /// <param name="bulbs">The bulbs.</param>
    /// <param name="distance">The fog in the distance.</param>
    public static Vector3 Shade(TRVersion.Game version, Surface surface, Vector3 point, Vector3 eye, float depth, IReadOnlyList<FogBulb> bulbs, DistanceFog? distance)
    {
        Vector3 color = version switch
        {
            TRVersion.Game.TR1 => surface.Texel * LowerLight(surface.Light, depth, distance, brightest: 1.5f),
            TRVersion.Game.TR2 => surface.Texel * LowerLight(surface.Light, depth, distance, brightest: 1.0f),
            TRVersion.Game.TR5 => AddTr5Bulbs(surface, point, eye, bulbs),
            TRVersion.Game.TombEngine => AddTombEngineBulbs(surface, point, eye, bulbs),
            _ => GetPlainColor(version, surface)
        };

        if (version is TRVersion.Game.TR1 or TRVersion.Game.TR2 || distance is not { } fog)
            return version.Native() == TRVersion.Game.TR4 ? HideInTr4Bulbs(color, surface, point, eye, bulbs) : Vector3.Clamp(color, Vector3.Zero, Vector3.One);

        bool byDistance = version == TRVersion.Game.TombEngine || version.IsTRX();
        float reached = ((byDistance ? Vector3.Distance(point, eye) : depth) / Level.SectorSizeUnit) - fog.Start;
        float hidden = Math.Clamp(reached / (fog.End - fog.Start), 0.0f, 1.0f);
        float brightness = Vector3.Dot(color, new Vector3(0.2126f, 0.7152f, 0.0722f));
        float share = !surface.IsAdditive ? 1.0f : version == TRVersion.Game.TombEngine ? brightness : 0.0f;

        color = Vector3.Lerp(color, fog.Color * share, hidden);
        return version.Native() == TRVersion.Game.TR4 ? HideInTr4Bulbs(color, surface, point, eye, bulbs) : Vector3.Clamp(color, Vector3.Zero, Vector3.One);
    }

    // The room light above 1.0 brightens the texture, or adds a quarter of itself in TR4 and TR5.
    private static Vector3 GetPlainColor(TRVersion.Game version, Surface surface)
        => version.Native() == TRVersion.Game.TR4
            ? (surface.Texel * MathF.Min(surface.Light, 1.0f)) + new Vector3(MathF.Max(surface.Light - 1.0f, 0.0f) * 64.0f / 255.0f)
            : surface.Texel * surface.Light;

    // The shade of TR1 and TR2 is 0 for the light 2.0 and 8192 for black, and each unit of fog adds one to it. Only then comes the brightest light that the game shows: in TR1 the end of its light table.
    private static float LowerLight(float light, float depth, DistanceFog? distance, float brightest)
    {
        float shade = (2.0f - light) * 4096.0f;

        if (distance is { } fog)
            shade += MathF.Max(depth - (fog.Start * Level.SectorSizeUnit), 0.0f);

        return Math.Clamp(2.0f - (shade / 4096.0f), 0.0f, brightest);
    }

    private static Vector3 HideInTr4Bulbs(Vector3 color, Surface surface, Vector3 point, Vector3 eye, IReadOnlyList<FogBulb> bulbs)
    {
        color = Vector3.Clamp(color, Vector3.Zero, Vector3.One);

        if (surface.IsAdditive || bulbs.Count == 0)
            return color;

        float hidden = 0.0f;

        foreach (FogBulb bulb in bulbs)
        {
            float toBulb = Vector3.Distance(bulb.Center, eye);
            Vector3 direction = Vector3.Normalize(point - eye);

            // A point behind the bulb counts as one at the distance of the bulb.
            Vector3 near = eye + (direction * MathF.Min(Vector3.Distance(point, eye), toBulb));

            // The distance to the line from the eye through the center. Beyond the center, seen from the eye, that is the distance to the center.
            Vector3 line = Vector3.Normalize(bulb.Center - eye);
            float along = Vector3.Dot(near - bulb.Center, line);
            float away = along > 0.0f ? Vector3.Distance(near, bulb.Center) : Vector3.Cross(near - eye, line).Length();

            if (away < bulb.Radius)
                hidden += bulb.Strength * (1.0f - (away * away / (bulb.Radius * bulb.Radius)));
        }

        return Vector3.Lerp(color, bulbs[0].Color, MathF.Min(hidden, 1.0f));
    }

    private static Vector3 AddTr5Bulbs(Surface surface, Vector3 point, Vector3 eye, IReadOnlyList<FogBulb> bulbs)
    {
        (Vector3 added, float hidden) = CountBulbs(point, eye, bulbs);
        float extra = MathF.Max(surface.Light - 1.0f, 0.0f) * 64.0f / 255.0f;
        return (surface.Texel * MathF.Max(MathF.Min(surface.Light, 1.0f) - hidden, 0.0f)) + new Vector3(extra) + added;
    }

    private static Vector3 AddTombEngineBulbs(Surface surface, Vector3 point, Vector3 eye, IReadOnlyList<FogBulb> bulbs)
    {
        (Vector3 added, float hidden) = CountBulbs(point, eye, bulbs);
        Vector3 color = surface.Texel * MathF.Max(surface.Light - hidden, 0.0f);
        return color + (added * (surface.IsAdditive ? Vector3.Dot(color, new Vector3(0.2126f, 0.7152f, 0.0722f)) : 1.0f));
    }

    // Walks from the eye to the point and counts the steps in each bulb.
    private static (Vector3 Added, float Hidden) CountBulbs(Vector3 point, Vector3 eye, IReadOnlyList<FogBulb> bulbs)
    {
        const int Steps = 4000;

        float step = Vector3.Distance(point, eye) / Steps;
        Vector3 added = Vector3.Zero;
        float hidden = 0.0f;

        foreach (FogBulb bulb in bulbs)
        {
            int inside = 0;

            for (int i = 0; i < Steps; i++)
            {
                if (Vector3.Distance(Vector3.Lerp(eye, point, (i + 0.5f) / Steps), bulb.Center) < bulb.Radius)
                    inside++;
            }

            hidden += inside * step * bulb.Strength;
            added += bulb.Color * (inside * step * bulb.Strength);
        }

        return (Vector3.Min(added, Vector3.One), MathF.Min(hidden, 1.0f));
    }
}
