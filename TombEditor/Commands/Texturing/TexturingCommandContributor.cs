#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Texturing;

/// <summary>
/// The Texturing command group: the cores <c>textures.*</c> and <c>animatedSets.*</c> for an agent (<see cref="ITexturingServices"/>). Two Queries answer pictures of texture tiles, cut
/// from the texture images without the renderer, so an agent that can see tells the textures apart by what they show; the Actions texture faces by rule or by list, clear them,
/// copy texturing between rooms, load and remove level textures and add, change and remove animated texture sets.
/// </summary>
/// <remarks>
/// The group claims no legacy command: the texturing commands of the menu, the toolbar and the mouse act on the selected texture and the selected sectors, and the commands that
/// manage the textures open windows, so they stay with <see cref="LegacyCommandContributor"/>.
/// </remarks>
/// <param name="editor">Gives the editor that the legacy commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of a legacy command, or <see langword="null"/> for the window of the moment.</param>
public sealed class TexturingCommandContributor(
    EditorAccessor editor,
    LegacyCommandStates states,
    ITexturingServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    private const string MediaType = "image/png";

    /// <inheritdoc />
    public override string Contributor => "texturing";

    /// <inheritdoc />
    protected override string CategoryKey => "Texturing.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<TexturePreviewArguments, TexturePreviewResult>(TexturingCommandIds.Preview, "Texturing.Preview", (arguments, context) => Attach(services.Preview(arguments), context));
        yield return Query<TextureSheetArguments, TextureSheetResult>(TexturingCommandIds.Sheet, "Texturing.Sheet", (arguments, context) => Attach(services.Sheet(arguments), context));

        yield return Core<ApplyTextureArguments, TexturingResult>(TexturingCommandIds.Apply, "Texturing.Apply", services.Apply);
        yield return Core<ApplyFaceTexturesArguments, TexturingResult>(TexturingCommandIds.ApplyFaces, "Texturing.ApplyFaces", services.ApplyFaces);
        yield return Core<ClearTexturesArguments, TexturingResult>(TexturingCommandIds.Clear, "Texturing.Clear", services.Clear);
        yield return Core<CopyRoomTexturingArguments, CopyTexturingResult>(TexturingCommandIds.CopyRoom, "Texturing.CopyRoom", services.CopyRoom);
        yield return Core<LoadTexturesArguments, LoadTexturesResult>(TexturingCommandIds.Load, "Texturing.Load", services.Load);
        yield return Core<RemoveTextureArguments, RemoveTextureResult>(TexturingCommandIds.Remove, "Texturing.Remove", services.Remove);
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
