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

    /// <summary>Gets a value indicating whether the engine has ropes and poles that Lara holds on to and jumps off.</summary>
    public required bool HasRopesAndPoles { get; init; }

    /// <summary>
    /// Gets a value indicating whether Lara can have keys and puzzle items when a level starts. TR4, TR5 and TombEngine keep them from level to level (<c>GF_RESETHUB</c> takes them away in TR4), and the script
    /// of TR2, TR3 and TRX can give her some (<c>GFE_ADD2INV</c>, <c>give_item</c>). In TR1 she starts with none.
    /// </summary>
    public required bool CanStartWithQuestItems { get; init; }

    /// <summary>Tells whether a level is judged with crawling.</summary>
    /// <param name="choice">What the builder chose for the level (<see cref="LevelSettings.LaraCanCrawl"/>), or <see langword="null"/> for the start value of the engine.</param>
    /// <returns><see langword="true"/> when the engine lets Lara crawl and the level uses it.</returns>
    public bool Crawls(bool? choice)
        => CanCrawl && (choice ?? StartsWithCrawling);

    /// <summary>Gets what a level stores when the builder decides whether it is judged with crawling: nothing where that is the start value of the engine.</summary>
    /// <param name="crawls">Whether the level is judged with crawling.</param>
    /// <returns>The value of <see cref="LevelSettings.LaraCanCrawl"/>.</returns>
    public bool? ChoiceOf(bool crawls)
        => crawls == StartsWithCrawling ? null : crawls;
}
