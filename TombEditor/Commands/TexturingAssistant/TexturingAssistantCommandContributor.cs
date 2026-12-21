#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.TexturingAssistant;

/// <summary>
/// The texturing assistant command group: the Queries <c>textures.tiles</c> (which tiles of a texture repeat and join, in which orientations) and <c>textures.check</c> (stretched,
/// scaled, turned and shifted textures in rooms, with suggested fixes) (<see cref="ITexturingAssistantServices"/>). They sit in the Texturing category of the palette and claim no
/// interactive command. The check only reports and suggests; the Texturing group applies a fix.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class TexturingAssistantCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ITexturingAssistantServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "texturing-assistant";

    /// <inheritdoc />
    protected override string CategoryKey => "TexturingAssistant.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<TextureTilesArguments, TextureTilesResult>(TexturingAssistantCommandIds.Tiles, "TexturingAssistant.Tiles", services.Tiles);
        yield return Query<TextureCheckArguments, TextureCheckResult>(TexturingAssistantCommandIds.Check, "TexturingAssistant.Check", services.Check);
    }
}
