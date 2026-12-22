#nullable enable

namespace TombEditor.Commands.Texturing;

/// <summary>
/// The cores of the Texturing group. Each reads the editor when it runs and shows nothing: an argument that names something that does not exist throws
/// <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>, and a state that cannot take the change throws <see cref="CommandRefusedException"/>. Every edit is
/// one undo step of the run that calls it, and none of them reads or changes what the user has selected.
/// </summary>
public interface ITexturingServices
{
    /// <summary>Cuts a tile or a rectangle of a level texture as a picture.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The answer and the picture.</returns>
    TexturePicture<TexturePreviewResult> Preview(TexturePreviewArguments arguments);

    /// <summary>Draws a page of the contact sheet of a level texture.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The answer and the picture.</returns>
    TexturePicture<TextureSheetResult> Sheet(TextureSheetArguments arguments);

    /// <summary>Textures the faces of an area that a rule names.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What changed.</returns>
    TexturingResult Apply(ApplyTextureArguments arguments);

    /// <summary>Textures a list of faces.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What changed.</returns>
    TexturingResult ApplyFaces(ApplyFaceTexturesArguments arguments);

    /// <summary>Removes the textures of the faces of an area that a rule names.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What changed.</returns>
    TexturingResult Clear(ClearTexturesArguments arguments);

    /// <summary>Copies the texturing of an area of one room onto another room.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What changed.</returns>
    CopyTexturingResult CopyRoom(CopyRoomTexturingArguments arguments);

    /// <summary>Loads image files as level textures.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new textures.</returns>
    LoadTexturesResult Load(LoadTexturesArguments arguments);

    /// <summary>Removes a level texture and untextures what used it.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What was removed.</returns>
    RemoveTextureResult Remove(RemoveTextureArguments arguments);

    /// <summary>Adds an animated texture set.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new set.</returns>
    AnimatedSetResult AddAnimatedSet(AddAnimatedSetArguments arguments);

    /// <summary>Changes an animated texture set.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The set after the change.</returns>
    AnimatedSetResult EditAnimatedSet(EditAnimatedSetArguments arguments);

    /// <summary>Removes an animated texture set.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The set that was removed.</returns>
    RemoveAnimatedSetResult RemoveAnimatedSet(RemoveAnimatedSetArguments arguments);

    /// <summary>Moves every face (and, if asked, every frame of an animated texture set) that uses one area of a texture to another area, or takes its texture away, as Remap texture does.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What changed.</returns>
    ReplaceTextureResult Replace(ReplaceTextureArguments arguments);

    /// <summary>Reads the footstep sounds and the bump mapping levels of the squares of an area of a level texture.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The sounds and levels.</returns>
    TileMapsResult GetTileMaps(GetTileMapsArguments arguments);

    /// <summary>Gives the squares of an area of a level texture a footstep sound, as one undo step of the level settings.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What changed.</returns>
    SetFootstepResult SetFootstep(SetFootstepArguments arguments);

    /// <summary>Gives the squares of an area of a level texture a bump mapping level, as one undo step of the level settings.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>What changed.</returns>
    SetBumpResult SetBump(SetBumpArguments arguments);
}
