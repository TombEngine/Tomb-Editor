#nullable enable

using System;
using System.Collections.Concurrent;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombLib.AgentGuides;

/// <summary>
/// The guides for agents on what an engine can do and how the scripts of a level reach it, written in <c>docs/engine-guides</c> and built into the library: one for
/// TombEngine, one for TRX and one for TRNG.
/// </summary>
/// <remarks>
/// A guide holds facts that were read from the source of its engine. Its last section, "Common practice", holds loose suggestions, which never stand above the wish of the user.
/// A guide can have a second part on scripting in depth, in a file beside it whose name ends in <c>-scripting</c>. An agent reads that part only when it asks for it.
/// </remarks>
public static class EngineGuide
{
    private const string ResourcePrefix = "TombLib.AgentGuides.";
    private const string Extension = ".md";
    private const string ScriptingEnding = "-scripting" + Extension;

    // The id that TombIDE gives to TombEngine, which is no name of a game version.
    private const string TombEngineId = "ten";

    private static readonly ConcurrentDictionary<string, GuideText> s_guides = new(StringComparer.Ordinal);

    /// <summary>Gets the guide of an engine.</summary>
    /// <param name="game">The game version.</param>
    /// <returns>The guide, or <see langword="null"/> for an engine that has none.</returns>
    public static GuideText? Of(TRVersion.Game game)
        => EngineSpec.OfOrUnknown(game).AgentGuide is { } file ? s_guides.GetOrAdd(file, Load) : null;

    /// <summary>Gets the second part of the guide of an engine, on scripting in depth.</summary>
    /// <param name="game">The game version.</param>
    /// <returns>The part, or <see langword="null"/> for an engine whose guide has none.</returns>
    public static GuideText? OfScripting(TRVersion.Game game)
    {
        if (EngineSpec.OfOrUnknown(game).AgentGuide is not { } file)
            return null;

        string scripting = file[..^Extension.Length] + ScriptingEnding;

        return typeof(EngineGuide).Assembly.GetManifestResourceInfo(ResourcePrefix + scripting) is null ? null : s_guides.GetOrAdd(scripting, Load);
    }

    /// <summary>Reads the name of an engine as an agent writes it: the name of a game version in any case, or <c>ten</c> for TombEngine.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The game version.</returns>
    /// <exception cref="ArgumentException">There is no engine of the name. The message lists the names.</exception>
    public static TRVersion.Game ParseEngine(string name)
    {
        if (string.Equals(name, TombEngineId, StringComparison.OrdinalIgnoreCase))
            return TRVersion.Game.TombEngine;

        string[] names = Enum.GetNames<TRVersion.Game>();

        return names.FirstOrDefault(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase)) is { } match
            ? Enum.Parse<TRVersion.Game>(match)
            : throw new ArgumentException($"There is no engine {name}. The engines are {string.Join(", ", names)}.");
    }

    private static GuideText Load(string fileName)
        => GuideText.OfResource(typeof(EngineGuide).Assembly, ResourcePrefix + fileName);
}
