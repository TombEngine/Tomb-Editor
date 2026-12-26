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
    /// <summary>The id of the check.</summary>
    public const string CheckId = "sounds";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Silent sounds: selected sounds whose sample files were not found, or that no loaded sound catalog has, and sounds that the animations of placed objects play and the level does not select. Selected sounds that "
            + "have no sample in their catalog are information.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        foreach ((string problem, string suggestion) in SilentSounds.Of(level.Settings))
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, null, null, problem, suggestion);

        if (UnheardSounds.NotSelected(level) is { } notSelected)
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, null, null, notSelected, "Select the sounds in the level settings.");

        if (UnheardSounds.WithoutSamples(level.Settings) is { } withoutSamples)
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Information, null, null, withoutSamples,
                "Nothing has to be done unless you expect to hear one of them; then give the sound a sample in a sound catalog of your own.");
        }
    }
}
