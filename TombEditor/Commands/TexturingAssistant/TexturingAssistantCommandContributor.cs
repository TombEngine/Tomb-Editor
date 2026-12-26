#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.TexturingAssistant;

/// <summary>
/// The texturing assistant command group: the Queries <c>textures.tiles</c> (which tiles of a texture repeat and join, in which orientations) and <c>textures.check</c> (stretched,
/// scaled, turned and shifted textures in rooms, with suggested fixes) (<see cref="ITexturingAssistantServices"/>). They sit in the Texturing category of the palette and claim no
/// interactive command. The check only reports and suggests; the Texturing group applies a fix.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class TexturingAssistantCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ITexturingAssistantServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "texturing-assistant";

    /// <inheritdoc />
    protected override string CategoryKey => "TexturingAssistant.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<TextureTilesArguments, TextureTilesResult>(TexturingAssistantCommandIds.Tiles, "TexturingAssistant.Tiles", arguments => services.Value.Tiles(arguments));
        yield return Query<TextureCheckArguments, TextureCheckResult>(TexturingAssistantCommandIds.Check, "TexturingAssistant.Check", arguments => services.Value.Check(arguments));
    }
}
