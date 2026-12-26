#nullable enable

using System;
using System.Collections.Concurrent;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombLib.AgentGuides;

/// <summary>
/// The guides for agents on what an engine can do and how a level creator reaches it, written in <c>docs/engine-guides</c> and built into the library: one for
/// TombEngine, one for TRX and one for TRNG.
/// </summary>
/// <remarks>
/// A guide holds facts that were read from the source of its engine. Its last section, "Common practice", holds loose suggestions, which never stand above the wish of the user.
/// </remarks>
public static class EngineGuide
{
    private const string ResourcePrefix = "TombLib.AgentGuides.";

    private static readonly ConcurrentDictionary<string, GuideText> s_guides = new(StringComparer.Ordinal);

    /// <summary>Gets the guide of an engine.</summary>
    /// <param name="game">The game version.</param>
    /// <returns>The guide, or <see langword="null"/> for an engine that has none.</returns>
    public static GuideText? Of(TRVersion.Game game)
        => EngineSpec.OfOrUnknown(game).AgentGuide is { } file ? s_guides.GetOrAdd(file, Load) : null;

    private static GuideText Load(string fileName)
        => GuideText.OfResource(typeof(EngineGuide).Assembly, ResourcePrefix + fileName);
}
