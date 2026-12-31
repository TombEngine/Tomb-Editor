#nullable enable

using TombEditor.Commands.LevelSetup;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The Objects command group: every interactive command of the type Objects (except the four that manage the wads and the sound catalogs of the level, which the LevelSetup group claims) plus the object
/// commands of the type Edit (<c>Delete</c>, <c>SelectAll</c>, the deletes of every object, trigger or light of the selected rooms, the delete of the missing objects and the search and replace of
/// objects).
/// </summary>
/// <remarks>
/// <c>Delete</c> and <c>SelectAll</c> are typed Edit but belong with the objects: <c>Delete</c> deletes the selected object and, in the 2D map, the selected rooms; <c>SelectAll</c> selects rooms or
/// sectors.
/// </remarks>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class ObjectsCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(s_claim, runner, states)
{
    private static readonly CommandGroupClaim s_claim = CommandGroupClaim.OfTypes(CommandType.Objects)
        .Including("Delete", "SelectAll", "DeleteMissingObjects", "DeleteAllObjects", "DeleteAllTriggers", "DeleteAllLights", "SearchAndReplaceObjects")
        .Excluding([.. LevelSetupCommandContributor.InteractiveCommandIds]);

    /// <inheritdoc />
    public override string Contributor => "objects";
}
