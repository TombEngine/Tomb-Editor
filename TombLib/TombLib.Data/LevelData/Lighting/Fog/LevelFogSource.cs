#nullable enable

namespace TombLib.LevelData.Lighting.Fog;

/// <summary>How the fog of a level was found in the script of the game.</summary>
public enum LevelFogSource
{
    /// <summary>The engine does not read any fog from a script.</summary>
    NotScripted,

    /// <summary>The script has the level. What it does not say about the fog is the default of the engine.</summary>
    Script,

    /// <summary>There is no script, or it cannot be read.</summary>
    NoScript,

    /// <summary>The script does not name the level.</summary>
    NoLevel,

    /// <summary>The script sets the fog of the level with something else than plain values, which only the game can work out.</summary>
    NotPlain
}
