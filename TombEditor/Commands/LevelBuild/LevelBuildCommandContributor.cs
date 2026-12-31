#nullable enable

using System.Collections.Generic;

namespace TombEditor.Commands.LevelBuild;

/// <summary>
/// The Level build command group: Build level and the two build-and-play commands of the File menu, which open the build window, and Check level, which looks for problems of the level.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class LevelBuildCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.None.Including([.. InteractiveCommandIds]), runner, states)
{
    /// <summary>Gets the interactive commands that the group claims: those of the type File that build or check the level. The Level files group leaves them out of its claim.</summary>
    internal static IReadOnlyList<string> InteractiveCommandIds { get; } = ["BuildLevel", "BuildAndPlay", "BuildAndPlayPreview", "CheckLevel"];

    /// <inheritdoc />
    public override string Contributor => "level-build";
}
