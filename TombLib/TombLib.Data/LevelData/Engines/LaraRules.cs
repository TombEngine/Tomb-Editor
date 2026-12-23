#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>What Lara can do in an engine by herself, without a flag of the sector.</summary>
public sealed record LaraRules
{
    /// <summary>Gets a value indicating whether Lara can crawl through a low passage.</summary>
    public required bool CanCrawl { get; init; }
}
