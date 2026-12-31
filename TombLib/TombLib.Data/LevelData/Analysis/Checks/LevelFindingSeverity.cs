#nullable enable

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>How bad a finding of a level check is.</summary>
public enum LevelFindingSeverity
{
    /// <summary>The level does not play as built: it has no start, or the engine skips or misreads part of it.</summary>
    Error,

    /// <summary>The level plays, but probably not as meant; the builder may have done it on purpose.</summary>
    Warning,

    /// <summary>A fact about the level that the builder may want to know. Nothing has to be done about it.</summary>
    Information
}
