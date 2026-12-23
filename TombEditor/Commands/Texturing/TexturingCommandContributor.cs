#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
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
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class TexturingCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ITexturingServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(s_claim, editor, states, text, getWindowOwner)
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
        yield return Query<TexturePreviewArguments, TexturePreviewResult>(TexturingCommandIds.Preview, "Texturing.Preview", (arguments, context) => Attach(services.Preview(arguments), context));
        yield return Query<TextureSheetArguments, TextureSheetResult>(TexturingCommandIds.Sheet, "Texturing.Sheet", (arguments, context) => Attach(services.Sheet(arguments), context));
        yield return Query<GetTileMapsArguments, TileMapsResult>(TexturingCommandIds.GetTileMaps, "Texturing.GetTileMaps", services.GetTileMaps);

        yield return Core<ApplyTextureArguments, TexturingResult>(TexturingCommandIds.Apply, "Texturing.Apply", services.Apply);
        yield return Core<ApplyFaceTexturesArguments, TexturingResult>(TexturingCommandIds.ApplyFaces, "Texturing.ApplyFaces", services.ApplyFaces);
        yield return Core<ClearTexturesArguments, TexturingResult>(TexturingCommandIds.Clear, "Texturing.Clear", services.Clear);
        yield return Core<CopyRoomTexturingArguments, CopyTexturingResult>(TexturingCommandIds.CopyRoom, "Texturing.CopyRoom", services.CopyRoom);
        yield return Core<LoadTexturesArguments, LoadTexturesResult>(TexturingCommandIds.Load, "Texturing.Load", services.Load);
        yield return Core<RemoveTextureArguments, RemoveTextureResult>(TexturingCommandIds.Remove, "Texturing.Remove", services.Remove);
        yield return Core<ReplaceTextureArguments, ReplaceTextureResult>(TexturingCommandIds.Replace, "Texturing.Replace", services.Replace);
        yield return Core<SetFootstepArguments, SetFootstepResult>(TexturingCommandIds.SetFootstep, "Texturing.SetFootstep", services.SetFootstep);
        yield return Core<SetBumpArguments, SetBumpResult>(TexturingCommandIds.SetBump, "Texturing.SetBump", services.SetBump);
        yield return Core<AddAnimatedSetArguments, AnimatedSetResult>(TexturingCommandIds.AddAnimatedSet, "Texturing.AddAnimatedSet", services.AddAnimatedSet);
        yield return Core<EditAnimatedSetArguments, AnimatedSetResult>(TexturingCommandIds.EditAnimatedSet, "Texturing.EditAnimatedSet", services.EditAnimatedSet);
        yield return Core<RemoveAnimatedSetArguments, RemoveAnimatedSetResult>(TexturingCommandIds.RemoveAnimatedSet, "Texturing.RemoveAnimatedSet", services.RemoveAnimatedSet);
    }

    private static TResult Attach<TResult>(TexturePicture<TResult> picture, CommandContext context)
    {
        context.Attach(picture.Name, MediaType, picture.Png);

        return picture.Result;
    }
}
