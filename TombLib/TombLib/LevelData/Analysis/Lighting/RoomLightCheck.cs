#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Lighting;

namespace TombLib.LevelData.Analysis.Lighting;

/// <summary>
/// Judges the estimated light of a room (<see cref="RoomLightEstimate"/>): whether it is too dark, and whether it is flat, its faces getting about the
/// same light whatever way they face. A flat room gets a suggested sun light, which gives the geometry depth the way light bouncing off the walls does.
/// A room meant to be dark is neither: it is reported with its measures and no problem.
/// </summary>
/// <remarks>
/// The check only reads and suggests; it never adds or changes a light.
/// </remarks>
public static class RoomLightCheck
{
    /// <summary>The room tag that marks a room as meant to be dark, compared ignoring case.</summary>
    public const string DarkTag = "dark";

    /// <summary>Tells whether a room carries the tag <see cref="DarkTag"/>.</summary>
    /// <param name="room">The room.</param>
    /// <returns><see langword="true"/> when one of its tags is <see cref="DarkTag"/>.</returns>
    public static bool IsTaggedDark(Room room)
        => room.Properties.Tags.Any(static tag => string.Equals(tag?.Trim(), DarkTag, StringComparison.OrdinalIgnoreCase));

    /// <summary>Checks the estimated light of a room.</summary>
    /// <param name="estimate">The estimate.</param>
    /// <param name="meantToBeDark">Whether the room is meant to be dark.</param>
    /// <returns>The report.</returns>
    public static RoomLightReport Check(RoomLightEstimate estimate, bool meantToBeDark)
    {
        Room room = estimate.Room;
        SectorLight[] floors = [.. estimate.Sectors.Where(static sector => sector.Brightness is not null)];
        float[] brightness = [.. floors.Select(static sector => sector.Brightness ?? 0.0f)];
        Vector3 meanColor = floors.Length == 0 ? Vector3.Zero : floors.Aggregate(Vector3.Zero, static (sum, sector) => sum + sector.Color) / floors.Length;
        float depth = estimate.Sectors.Count == 0 ? 0.0f : estimate.Sectors.Average(static sector => sector.Depth);
        float? mean = brightness.Length == 0 ? null : brightness.Average();

        var problems = new List<LightingProblem>();

        if (!meantToBeDark && mean < LightingThresholds.TooDark)
            problems.Add(LightingProblem.TooDark);

        if (!meantToBeDark && estimate.Sectors.Count > 0 && depth < LightingThresholds.Flat)
            problems.Add(LightingProblem.Flat);

        LightInstance[] suns = [.. room.Objects.OfType<LightInstance>().Where(static light => light.Type == LightType.Sun)];

        return new RoomLightReport(
            room,
            floors.Length,
            mean,
            brightness.Length == 0 ? null : brightness.Min(),
            brightness.Length == 0 ? null : brightness.Max(),
            brightness.Count(static value => value < LightingThresholds.TooDark),
            meanColor,
            depth,
            estimate.BakedLights.Count(static light => light.Enabled),
            estimate.BakedLights.Count(LightProbe.IsDirectional),
            suns.Length,
            meantToBeDark,
            problems,
            problems.Contains(LightingProblem.Flat) ? SuggestSun(estimate, suns.FirstOrDefault(), meanColor) : null);
    }

    // A sun light that brings the depth of the room to the suggested depth: the sun of the room made stronger and turned on, or a new one in the middle of
    // the room, which is where lights.set-room-sun puts it. Its effect is measured with the room's other baked lights; when the geometry blocks it, the
    // suggestion turns its obstruction off if that helps.
    private static SunSuggestion SuggestSun(RoomLightEstimate estimate, LightInstance? sun, Vector3 meanColor)
    {
        Room room = estimate.Room;
        Vector3 color = sun is not null && sun.Color.GetLuma() > 0.01f ? sun.Color : SuggestedColor(room, meanColor);
        var candidate = new LightInstance(LightType.Sun)
        {
            Position = sun?.Position ?? room.GetLocalCenter(),
            Color = color,
            RotationY = sun?.RotationY ?? LightingThresholds.SuggestedSunHeading,
            RotationX = sun?.RotationX ?? LightingThresholds.SuggestedSunTilt,
            IsObstructedByRoomGeometry = sun?.IsObstructedByRoomGeometry ?? true
        };

        // The strongest share of a sun that one of the six axis faces gets is the largest component of its direction; the face opposite gets none.
        Vector3 direction = candidate.GetDirection();
        float reach = Math.Max(Math.Abs(direction.X), Math.Max(Math.Abs(direction.Y), Math.Abs(direction.Z)));
        float intensity = Math.Min(LightingThresholds.MaxSuggestedSunIntensity, LightingThresholds.SuggestedDepth / (color.GetLuma() * reach));

        // A sun that is already stronger is kept as strong: the room is flat because the geometry blocks it, not because it is weak.
        if (sun is not null && sun.Enabled && sun.IsStaticallyUsed)
            intensity = Math.Max(intensity, sun.Intensity);

        candidate.Intensity = intensity;

        LightInstance[] others = [.. estimate.BakedLights.Where(light => !ReferenceEquals(light, sun))];
        float expected = estimate.MeanDepthWith([.. others, candidate]);

        if (expected < LightingThresholds.Flat && candidate.IsObstructedByRoomGeometry)
        {
            candidate.IsObstructedByRoomGeometry = false;
            float unobstructed = estimate.MeanDepthWith([.. others, candidate]);

            if (unobstructed > expected)
                expected = unobstructed;
            else
                candidate.IsObstructedByRoomGeometry = true;
        }

        return new SunSuggestion(sun, color, intensity, candidate.RotationY, candidate.RotationX, candidate.IsObstructedByRoomGeometry, expected);
    }

    // The color of a new sun: the hue of the room's own light, halfway to white so the sun tints the room without coloring it. Gray in a game version that
    // lights rooms in gray, where only the brightness of a color counts.
    private static Vector3 SuggestedColor(Room room, Vector3 meanColor)
    {
        float strongest = Math.Max(meanColor.X, Math.Max(meanColor.Y, meanColor.Z));

        if (RoomAmbientLight.IsGrayOnly(room.Level.Settings.GameVersion) || strongest < 0.001f)
            return Vector3.One;

        return Vector3.Lerp(Vector3.One, meanColor / strongest, 0.5f);
    }
}
