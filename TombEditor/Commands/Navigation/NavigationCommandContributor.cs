#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The Navigation command group: <c>view.focus</c>, which moves the selection and the view of the user to what an agent works on, so the user can follow it, and <c>view.selection</c>, a Query
/// that reads what the user has selected without changing it (<see cref="INavigationServices"/>), and <c>view.look</c>, a Query that answers a picture of the level drawn offscreen with a camera of its own (<see cref="ILookServices"/>). Under their interactive ids (Interactive wrappers) the
/// group declares two commands of the Edit menu that find things for the user: Search, which opens the search window, and the widening of a half selection to whole sectors
/// (<see cref="NavigationInteractiveCommands"/>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="look">The core of the look, of the same level.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class NavigationCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<INavigationServices> services,
    ICurrent<ILookServices> look,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None.Including("Search", "WidenHalfSelection"), runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "navigation";

    /// <inheritdoc />
    protected override string CategoryKey => "Navigation.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<FocusArguments, FocusResult>(NavigationCommandIds.Focus, "Navigation.Focus", arguments => services.Value.Focus(arguments));
        yield return Query<SelectionResult>(NavigationCommandIds.Selection, "Navigation.Selection", () => services.Value.Selection());
        yield return Query<LookArguments, LookResult>(NavigationCommandIds.Look, "Navigation.Look", Look);
    }

    private LookResult Look(LookArguments arguments, CommandContext context)
    {
        LookAnswer answer = look.Value.Look(arguments);

        context.Attach(answer.Result.Image, "image/png", answer.Png);

        return answer.Result;
    }
}
