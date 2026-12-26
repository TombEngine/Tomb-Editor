#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Lighting;

/// <summary>Says in plain words what an engine ignores or changes about a light of a type (<see cref="LightRules"/>).</summary>
public static class LightNotes
{
    /// <summary>Gives the notes about a type of light.</summary>
    /// <param name="type">The type of the light.</param>
    /// <param name="version">The game version of the level.</param>
    /// <returns>The notes; empty when there is nothing to say. When the engine does nothing with the type, the first note says so.</returns>
    public static IReadOnlyList<string> For(LightType type, TRVersion.Game version)
    {
        LightRules rules = EngineSpec.OfOrUnknown(version).Lights;
        bool lightsMoveables = rules.LightsMoveables(type);
        var notes = new List<string>();

        if (!rules.IsAvailable(type))
            notes.Add($"A {LightTypeTraits.NameOf(type)} does nothing in {version}: the compiler drops it before TR4.");
        else if (!lightsMoveables && type is not LightType.Effect)
            notes.Add($"A {LightTypeTraits.NameOf(type)} does not light moveables in {version}: it is only baked into the rooms.");

        if (type is LightType.Effect)
            notes.Add("An effect light is only baked into the rooms; it never lights moveables.");

        if (type is LightType.FogBulb && lightsMoveables)
            notes.Add("A fog bulb is not baked into the rooms; the game draws it as fog around its position.");

        if (!rules.HasColor)
            notes.Add($"{version} lights rooms in gray and gives moveables no light color: only the brightness of the color counts.");

        if (type is LightType.FogBulb && lightsMoveables && !rules.HasFogBulbColor)
            notes.Add($"{version} takes the density of a fog bulb from its intensity and ignores its color.");

        return notes;
    }
}
