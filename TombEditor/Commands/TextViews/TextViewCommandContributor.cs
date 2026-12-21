#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.TextViews;

/// <summary>
/// The Text views command group: the Queries that draw a room as text, a top-down map (<c>rooms.map</c>) and a side section (<c>rooms.section</c>) (<see cref="ITextViewServices"/>).
/// They sit in the Rooms category of the palette. The group claims no interactive command.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class TextViewCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ITextViewServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "text-views";

    /// <inheritdoc />
    protected override string CategoryKey => "TextViews.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<RoomMapArguments, RoomMapResult>(TextViewCommandIds.Map, "TextViews.Map", services.Map);
        yield return Query<RoomSectionArguments, RoomSectionResult>(TextViewCommandIds.Section, "TextViews.Section", services.Section);
    }
}
