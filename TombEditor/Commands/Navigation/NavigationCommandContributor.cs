#nullable enable

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The Navigation command group: the two commands of the Edit menu that find things for the user, Search, which opens the search window, and the widening of a half selection to whole sectors
/// (<see cref="NavigationInteractiveCommands"/>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class NavigationCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.None.Including("Search", "WidenHalfSelection"), runner, states)
{
    /// <inheritdoc />
    public override string Contributor => "navigation";
}
