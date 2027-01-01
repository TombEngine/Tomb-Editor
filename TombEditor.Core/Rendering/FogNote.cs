#nullable enable

namespace TombEditor.Rendering;

/// <summary>Why the fog of the 3D view may not be the one of the game, which the view tells the user.</summary>
public enum FogNote
{
    /// <summary>The fog is as the script says.</summary>
    None,

    /// <summary>There is no script, or it cannot be read.</summary>
    NoScript,

    /// <summary>The script does not have the level.</summary>
    NoLevel,

    /// <summary>The script works out the fog while the game runs.</summary>
    NotPlain,

    /// <summary>The script has the level but gives it no distance fog, and the engine has none by itself.</summary>
    NoDistance,

    /// <summary>The script turns the fog bulbs off, although the user wants to see them.</summary>
    NoBulbs
}
