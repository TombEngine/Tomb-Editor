#nullable enable

using TombEditor.Commands.LevelBuild;

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The Level files command group: the interactive commands of the type <see cref="CommandType.File"/> (<see cref="LevelFileInteractiveCommands"/>) but the three that build the level, which the
/// Level build group claims.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class LevelFilesCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.File).Excluding([.. LevelBuildCommandContributor.InteractiveCommandIds]), runner, states)
{
    /// <inheritdoc />
    public override string Contributor => "level-files";
}
