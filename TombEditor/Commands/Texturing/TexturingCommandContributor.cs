#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Texturing;

/// <summary>
/// The Texturing command group: every interactive command of the type Textures but the three of the portal opacity, each declared under its interactive id, and the cores <c>textures.*</c> and
/// <c>animatedSets.*</c> for an agent (<see cref="ITexturingServices"/>). Two Queries answer pictures of texture tiles, cut from the texture images without the renderer, so an agent that
/// can see tells the textures apart by what they show, and one reads the footstep sounds and bump levels of texture squares; the Actions texture faces by rule or by list, clear them, copy texturing between rooms, load and remove level textures, add,
/// change and remove animated texture sets and set the footstep sounds and bump levels of texture squares.
/// </summary>
/// <remarks>
/// <para>
/// The interactive ids are Interactive wrappers over the selected texture, the selected sectors and the texture files of the level (<see cref="TexturingInteractiveCommands"/>); they keep their
/// menus, keys and toasts. The commands that open a window (the load and the removal of textures, which ask first, the search, the remap and the animation ranges) are claimed too, and
/// declared exactly as before. The search and the remap open windows of feature slices, which the command groups do not reference, so their bodies stay in the command table.
/// </para>
/// <para>
/// The three commands of the portal opacity (<c>ToggleNoOpacity</c>, <c>ToggleOpacity</c>, <c>ToggleOpacity2</c>) are typed Textures but change a property of the selected portal, as the
/// toggle of the classic portal mirror does; the Sectors group claims them beside that toggle (<see cref="SectorsCommandContributor.PortalOpacityCommandIds"/>).
/// </para>
/// </remarks>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class TexturingCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ITexturingServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(s_claim, runner, states, text)
{
    private const string MediaType = "image/png";

    private static readonly CommandGroupClaim s_claim = CommandGroupClaim.OfTypes(CommandType.Textures).Excluding([.. SectorsCommandContributor.PortalOpacityCommandIds]);

    /// <inheritdoc />
    public override string Contributor => "texturing";

    /// <inheritdoc />
    protected override string CategoryKey => "Texturing.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<TexturePreviewArguments, TexturePreviewResult>(TexturingCommandIds.Preview, "Texturing.Preview", (arguments, context) => Attach(services.Value.Preview(arguments), context));
        yield return Query<TextureSheetArguments, TextureSheetResult>(TexturingCommandIds.Sheet, "Texturing.Sheet", (arguments, context) => Attach(services.Value.Sheet(arguments), context));
        yield return Query<GetTileMapsArguments, TileMapsResult>(TexturingCommandIds.GetTileMaps, "Texturing.GetTileMaps", arguments => services.Value.GetTileMaps(arguments));

        yield return Core<ApplyTextureArguments, TexturingResult>(TexturingCommandIds.Apply, "Texturing.Apply", arguments => services.Value.Apply(arguments));
        yield return Core<ApplyFaceTexturesArguments, TexturingResult>(TexturingCommandIds.ApplyFaces, "Texturing.ApplyFaces", arguments => services.Value.ApplyFaces(arguments));
        yield return Core<ClearTexturesArguments, TexturingResult>(TexturingCommandIds.Clear, "Texturing.Clear", arguments => services.Value.Clear(arguments));
        yield return Core<CopyRoomTexturingArguments, CopyTexturingResult>(TexturingCommandIds.CopyRoom, "Texturing.CopyRoom", arguments => services.Value.CopyRoom(arguments));
        yield return Core<LoadTexturesArguments, LoadTexturesResult>(TexturingCommandIds.Load, "Texturing.Load", arguments => services.Value.Load(arguments));
        yield return Core<RemoveTextureArguments, RemoveTextureResult>(TexturingCommandIds.Remove, "Texturing.Remove", arguments => services.Value.Remove(arguments));
        yield return Core<ReplaceTextureArguments, ReplaceTextureResult>(TexturingCommandIds.Replace, "Texturing.Replace", arguments => services.Value.Replace(arguments));
        yield return Core<SetFootstepArguments, SetFootstepResult>(TexturingCommandIds.SetFootstep, "Texturing.SetFootstep", arguments => services.Value.SetFootstep(arguments));
        yield return Core<SetBumpArguments, SetBumpResult>(TexturingCommandIds.SetBump, "Texturing.SetBump", arguments => services.Value.SetBump(arguments));
        yield return Core<AddAnimatedSetArguments, AnimatedSetResult>(TexturingCommandIds.AddAnimatedSet, "Texturing.AddAnimatedSet", arguments => services.Value.AddAnimatedSet(arguments));
        yield return Core<EditAnimatedSetArguments, AnimatedSetResult>(TexturingCommandIds.EditAnimatedSet, "Texturing.EditAnimatedSet", arguments => services.Value.EditAnimatedSet(arguments));
        yield return Core<RemoveAnimatedSetArguments, RemoveAnimatedSetResult>(TexturingCommandIds.RemoveAnimatedSet, "Texturing.RemoveAnimatedSet", arguments => services.Value.RemoveAnimatedSet(arguments));
    }

    private static TResult Attach<TResult>(TexturePicture<TResult> picture, CommandContext context)
    {
        context.Attach(picture.Name, MediaType, picture.Png);

        return picture.Result;
    }
}
