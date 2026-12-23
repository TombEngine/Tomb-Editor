#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>What Lara can do in an engine by herself, without a flag of the sector.</summary>
public sealed record LaraRules
{
    /// <summary>Gets a value indicating whether the engine lets Lara crawl through a low passage. In TRX it does by default, and a player can switch crawling off or on (<c>enable_crawling</c>).</summary>
    public required bool CanCrawl { get; init; }

    /// <summary>
    /// Gets a value indicating whether a level is judged with crawling as long as the builder does not change it. The levels of TR1X and TR2X are not, although Lara can crawl there: their games
    /// were made without it.
    /// </summary>
    public required bool StartsWithCrawling { get; init; }
}
