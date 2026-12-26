#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.TextViews;

/// <summary>
/// The Text views command group: the Queries that draw a room as text, a top-down map (<c>rooms.map</c>) and a side section (<c>rooms.section</c>) (<see cref="ITextViewServices"/>).
/// They sit in the Rooms category of the palette. The group claims no interactive command.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class TextViewCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ITextViewServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "text-views";

    /// <inheritdoc />
    protected override string CategoryKey => "TextViews.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<RoomMapArguments, RoomMapResult>(TextViewCommandIds.Map, "TextViews.Map", arguments => services.Value.Map(arguments));
        yield return Query<RoomSectionArguments, RoomSectionResult>(TextViewCommandIds.Section, "TextViews.Section", arguments => services.Value.Section(arguments));
    }
}
