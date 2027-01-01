using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting.Fog;

namespace TombEditor.Rendering;

/// <summary>The fog of one picture of the 3D view, as the engine of the level shows it.</summary>
public sealed class SceneFog
{
    /// <summary>The number of bulbs that a picture can show (<c>Fog.hlsli</c>).</summary>
    internal const int MaxBulbs = 32;

    private readonly FogBulb[] _bulbs;

    private SceneFog(FogRules rules, FogBulb[] bulbs, DistanceFog? distance)
    {
        Rules = rules;
        _bulbs = bulbs;
        Distance = distance;
    }

    /// <summary>Gets the rules of the engine.</summary>
    internal FogRules Rules { get; }

    /// <summary>Gets the bulbs, the nearest first.</summary>
    internal ReadOnlySpan<FogBulb> Bulbs => _bulbs;

    /// <summary>Gets the fog that the picture fades into with the distance.</summary>
    internal DistanceFog? Distance { get; }

    /// <summary>Gives the fog of a picture.</summary>
    /// <param name="level">The level.</param>
    /// <param name="flipped">Whether the picture shows the rooms of the flipped state.</param>
    /// <param name="script">The fog that the script gives the level.</param>
    /// <param name="switches">What the user wants to see.</param>
    /// <param name="eye">The place of the camera.</param>
    /// <param name="isGameView">Whether the camera stands where the one of the game can. The camera of the editor is outside of the level, so it sees every bulb and no distance fog.</param>
    /// <returns>The fog, or <see langword="null"/> when there is none to show.</returns>
    public static SceneFog? Create(Level level, bool flipped, LevelFog script, FogSwitches switches, Vector3 eye, bool isGameView)
    {
        EngineSpec engine = level.Settings.Engine;
        FogRules rules = engine.Fog;
        FogSwitches shown = GetShown(rules, script, switches);

        FogBulb[] bulbs = shown.ShowsBulbs ? FindBulbs(level, flipped, script, eye, isGameView) : [];
        DistanceFog? distance = shown.ShowsDistance && isGameView ? GetDistance(rules, script, shown.ShowsBulbs) : null;

        return bulbs.Length > 0 || distance is not null ? new SceneFog(rules, bulbs, distance) : null;
    }

    /// <summary>Tells why the fog may not be the one of the game.</summary>
    /// <param name="rules">The fog of the engine.</param>
    /// <param name="script">The fog that the script gives the level.</param>
    /// <param name="switches">What the user wants to see.</param>
    /// <param name="isGameView">Whether the camera stands where the one of the game can.</param>
    /// <returns>The note, which is <see cref="FogNote.None"/> as well when nothing that is shown comes from the script.</returns>
    public static FogNote GetNote(FogRules rules, LevelFog script, FogSwitches switches, bool isGameView)
    {
        // The script gives the distance fog, and its color to the bulbs that have none of their own.
        bool showsDistance = switches.ShowsDistance && rules.HasDistance && isGameView;
        bool usesScript = showsDistance || (switches.ShowsBulbs && rules.HasBulbsOrDistanceColor);

        return script.Source switch
        {
            _ when !usesScript => FogNote.None,
            LevelFogSource.NoScript => FogNote.NoScript,
            LevelFogSource.NoLevel => FogNote.NoLevel,
            LevelFogSource.NotPlain => FogNote.NotPlain,
            LevelFogSource.Script when showsDistance && GetDistance(rules, script, switches.ShowsBulbs) is null => FogNote.NoDistance,
            _ => switches.ShowsBulbs && script.ForcesBulbs == false ? FogNote.NoBulbs : FogNote.None
        };
    }

    /// <summary>Changes the light of a sprite, which has the same fog everywhere. No engine has both sprites and fog bulbs, so only the distance counts.</summary>
    /// <param name="light">The light of the sprite, which gets lower.</param>
    /// <param name="center">The center of the sprite.</param>
    /// <param name="eye">The place of the camera.</param>
    /// <param name="depth">The distance of the center straight ahead of the camera.</param>
    /// <returns>The color that the fog adds to the picture.</returns>
    internal Vector3 ShadeSprite(ref Vector3 light, Vector3 center, Vector3 eye, float depth)
    {
        if (Distance is not { } fog)
            return Vector3.Zero;

        bool byDepth = Rules.DistanceFormula is DistanceFogFormula.LowersLightByDepth or DistanceFogFormula.FadesByDepth;
        float sectors = (byDepth ? depth : Vector3.Distance(center, eye)) / Level.SectorSizeUnit;
        float hidden = Math.Clamp((sectors - fog.Start) / Math.Max(fog.End - fog.Start, 1.0f / Level.SectorSizeUnit), 0.0f, 1.0f);

        // As in Fog.hlsli.
        if (Rules.DistanceFormula == DistanceFogFormula.LowersLightByDepth)
        {
            light = Vector3.Max(light - new Vector3(hidden * 2.0f), Vector3.Zero);
            return Vector3.Zero;
        }

        light *= 1.0f - hidden;
        return fog.Color * hidden;
    }

    // What the engine has and the script allows of what the user wants to see.
    private static FogSwitches GetShown(FogRules rules, LevelFog script, FogSwitches switches)
        => new(switches.ShowsBulbs && rules.HasBulbs && script.ForcesBulbs != false, switches.ShowsDistance && rules.HasDistance);

    private static DistanceFog? GetDistance(FogRules rules, LevelFog script, bool showsBulbs)
    {
        if (script.Range is null && rules.DefaultDistance is null)
            return null;

        DistanceFog fog = rules.DefaultDistance ?? default;

        if (script.Range is var (start, end))
            fog = fog with { Start = start, End = end };

        // A game that shows its bulbs fades to black there. Without its bulbs it fades to the color of its script.
        bool isBlack = rules.HasBulbsOrDistanceColor && (script.ForcesBulbs ?? showsBulbs);
        return isBlack ? fog : fog with { Color = script.Color ?? fog.Color };
    }

    // The game does not ask which room a bulb is in, so rooms that the view leaves out count too.
    private static FogBulb[] FindBulbs(Level level, bool flipped, LevelFog script, Vector3 eye, bool isGameView)
    {
        EngineSpec engine = level.Settings.Engine;
        float reach = isGameView && engine.Fog.BulbReach is { } sectors ? sectors * Level.SectorSizeUnit : float.PositiveInfinity;
        int limit = isGameView ? Math.Min(engine.Fog.MaxVisibleBulbs, MaxBulbs) : MaxBulbs;
        var found = new List<(FogBulb Bulb, float Distance)>();

        foreach (Room? room in level.Rooms)
        {
            if (room is null || room.IsAlternate)
                continue;

            Room shown = flipped ? room.AlternateRoom ?? room : room;

            foreach (ObjectInstance instance in shown.Objects)
            {
                if (instance is not LightInstance light || FogBulb.FromLight(light, engine, script.Color ?? Vector3.Zero) is not { } bulb)
                    continue;

                float distance = Vector3.Distance(bulb.Center, eye);

                if (distance < reach)
                    found.Add((bulb, distance));
            }
        }

        found.Sort(static (left, right) => left.Distance.CompareTo(right.Distance));

        var bulbs = new FogBulb[Math.Min(found.Count, limit)];

        for (int i = 0; i < bulbs.Length; i++)
            bulbs[i] = found[i].Bulb;

        return bulbs;
    }
}
