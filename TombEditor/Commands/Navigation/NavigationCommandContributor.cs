#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The Navigation command group: <c>view.focus</c>, which moves the selection and the view of the user to what an agent works on, so the user can follow it, and <c>view.selection</c>, a Query
/// that reads what the user has selected without changing it (<see cref="INavigationServices"/>), and <c>view.look</c>, a Query that answers a picture of the level drawn offscreen with a camera of its own (<see cref="ILookServices"/>), and <c>view.current</c>, a Query that
/// reads what the user sees in the 3D view (<see cref="ICurrentViewServices"/>). Under their interactive ids (Interactive wrappers) the
/// group declares two commands of the Edit menu that find things for the user: Search, which opens the search window, and the widening of a half selection to whole sectors
/// (<see cref="NavigationInteractiveCommands"/>).
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="look">The core of the look.</param>
/// <param name="current">The core of the read of the 3D view.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class NavigationCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    INavigationServices services,
    ILookServices look,
    ICurrentViewServices current,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None.Including("Search", "WidenHalfSelection"), editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "navigation";

    /// <inheritdoc />
    protected override string CategoryKey => "Navigation.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<FocusArguments, FocusResult>(NavigationCommandIds.Focus, "Navigation.Focus", services.Focus);
        yield return Query<SelectionResult>(NavigationCommandIds.Selection, "Navigation.Selection", services.Selection);
        yield return Query<CurrentViewArguments, CurrentViewResult>(NavigationCommandIds.Current, "Navigation.Current", ReadCurrent);
        yield return Query<LookArguments, LookResult>(NavigationCommandIds.Look, "Navigation.Look", Look);
    }

    private CurrentViewResult ReadCurrent(CurrentViewArguments arguments, CommandContext context)
    {
        CurrentViewAnswer answer = current.Read(arguments);

        if (answer is { Png: { } png, Result.Image: { } name })
            context.Attach(name, "image/png", png);

        return answer.Result;
    }

    private LookResult Look(LookArguments arguments, CommandContext context)
    {
        LookAnswer answer = look.Look(arguments);

        context.Attach(answer.Result.Image, "image/png", answer.Png);

        return answer.Result;
    }
}
