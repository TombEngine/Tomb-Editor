#nullable enable

using System.Collections.Generic;

namespace TombEditor.Commands.LevelSetup;

/// <summary>
/// The LevelSetup command group: the four interactive commands of the type Objects that manage the wads and the sound catalogs of the level (<c>AddWad</c>, <c>RemoveWads</c>, <c>ReloadWads</c> and
/// <c>ReloadSounds</c>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class LevelSetupCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.None.Including([.. InteractiveCommandIds]), runner, states)
{
    /// <summary>Gets the interactive commands that the group claims: the four of the type Objects that manage the wads and the sound catalogs of the level. The Objects group leaves them out of its claim.</summary>
    internal static IReadOnlyList<string> InteractiveCommandIds { get; } = ["AddWad", "RemoveWads", "ReloadWads", "ReloadSounds"];

    /// <inheritdoc />
    public override string Contributor => "level-setup";
}
