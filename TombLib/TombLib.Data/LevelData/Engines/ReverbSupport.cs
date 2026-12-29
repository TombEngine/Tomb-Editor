#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>Which games of an engine play the reverb of a room.</summary>
public enum ReverbSupport
{
    /// <summary>The engine plays it.</summary>
    Played,

    /// <summary>The original game for PC does not play it. Rebuilt versions of the game can.</summary>
    NotInOriginal,

    /// <summary>The game plays it only when a patch is applied.</summary>
    WithPatch
}
