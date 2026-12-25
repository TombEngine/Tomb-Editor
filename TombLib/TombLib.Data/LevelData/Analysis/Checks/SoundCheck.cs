#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Sounds;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>Checks the selected sounds of the level: the game plays none that no sound catalog has or whose samples are all missing (<see cref="SilentSounds"/>).</summary>
public sealed class SoundCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "sounds";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Silent sounds: selected sounds whose sample files were not found, or that no loaded sound catalog has.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => SilentSounds.Of(level.Settings).Select(static sound => new LevelFinding(CheckId, LevelFindingSeverity.Warning, null, null, sound.Problem, sound.Suggestion));
}
