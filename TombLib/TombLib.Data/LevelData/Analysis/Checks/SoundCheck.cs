#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Analysis.Sounds;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the sounds of the level: selected sounds that the game does not play, because no sound catalog has them or their samples are missing (<see cref="SilentSounds"/>), and sounds that placed
/// objects play without being selected (<see cref="UnheardSounds"/>).
/// </summary>
public sealed class SoundCheck : ILevelCheck
{
    private static readonly FindingFormat s_selectThem = new("Sounds.SelectThem", "Select the sounds in the level settings.");
    private static readonly FindingFormat s_maybeAddSample = new("Sounds.MaybeAddSample", "Nothing has to be done unless you expect to hear one of them; then give the sound a sample in a sound catalog of your own.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "sounds";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Sounds.Name", "Sounds");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Sounds.Description",
        "Looks for sounds that the level needs and the game does not play: not selected, in no loaded catalog, or without samples.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        foreach ((FindingText problem, FindingText suggestion) in SilentSounds.Of(level.Settings))
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, null, null, problem, suggestion);

        if (UnheardSounds.NotSelected(level) is { } notSelected)
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, null, null, notSelected, s_selectThem);

        if (UnheardSounds.WithoutSamples(level.Settings) is { } withoutSamples)
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Information, null, null, withoutSamples, s_maybeAddSample);
        }
    }
}
