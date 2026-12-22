#nullable enable

namespace TombEditor.Commands.Texturing;

/// <summary>
/// The ids of the cores of the Texturing command group: the two queries that show texture tiles as pictures, the query that reads the footstep sounds and bump levels of texture
/// squares, and the Actions that texture faces, copy texturing between rooms, load and remove level textures, edit the animated texture sets and set the footstep sounds and bump
/// levels of texture squares.
/// </summary>
public static class TexturingCommandIds
{
    /// <summary>Shows one tile or a rectangle of a level texture as a picture (<see cref="TexturePreviewArguments"/>, answering <see cref="TexturePreviewResult"/> and a PNG).</summary>
    public const string Preview = "textures.preview";

    /// <summary>Shows a page of the tiles of a level texture with their indexes as a picture (<see cref="TextureSheetArguments"/>, answering <see cref="TextureSheetResult"/> and a PNG).</summary>
    public const string Sheet = "textures.sheet";

    /// <summary>Textures the faces of an area that a rule names (<see cref="ApplyTextureArguments"/>, answering <see cref="TexturingResult"/>).</summary>
    public const string Apply = "textures.apply";

    /// <summary>Textures a list of faces (<see cref="ApplyFaceTexturesArguments"/>, answering <see cref="TexturingResult"/>).</summary>
    public const string ApplyFaces = "textures.apply-faces";

    /// <summary>Removes the textures of the faces of an area that a rule names (<see cref="ClearTexturesArguments"/>, answering <see cref="TexturingResult"/>).</summary>
    public const string Clear = "textures.clear";

    /// <summary>Copies the texturing of an area of one room onto another room (<see cref="CopyRoomTexturingArguments"/>, answering <see cref="CopyTexturingResult"/>).</summary>
    public const string CopyRoom = "textures.copy-room";

    /// <summary>Loads image files as level textures (<see cref="LoadTexturesArguments"/>, answering <see cref="LoadTexturesResult"/>).</summary>
    public const string Load = "textures.load";

    /// <summary>Removes a level texture and untextures what used it (<see cref="RemoveTextureArguments"/>, answering <see cref="RemoveTextureResult"/>).</summary>
    public const string Remove = "textures.remove";

    /// <summary>Adds an animated texture set (<see cref="AddAnimatedSetArguments"/>, answering <see cref="AnimatedSetResult"/>).</summary>
    public const string AddAnimatedSet = "animatedSets.add";

    /// <summary>Changes an animated texture set (<see cref="EditAnimatedSetArguments"/>, answering <see cref="AnimatedSetResult"/>).</summary>
    public const string EditAnimatedSet = "animatedSets.edit";

    /// <summary>Removes an animated texture set (<see cref="RemoveAnimatedSetArguments"/>, answering <see cref="RemoveAnimatedSetResult"/>).</summary>
    public const string RemoveAnimatedSet = "animatedSets.remove";

    /// <summary>Moves every face that uses one area of a texture to another area, as Remap texture does.</summary>
    public const string Replace = "textures.replace";

    /// <summary>Reads the footstep sounds and the bump mapping levels of the squares of a level texture, as the Texture sounds and Bump maps windows show them (<see cref="GetTileMapsArguments"/>, answering <see cref="TileMapsResult"/>).</summary>
    public const string GetTileMaps = "textures.get-tile-maps";

    /// <summary>Gives the squares of an area of a level texture a footstep sound, as the Texture sounds window does (<see cref="SetFootstepArguments"/>, answering <see cref="SetFootstepResult"/>).</summary>
    public const string SetFootstep = "textures.set-footstep";

    /// <summary>Gives the squares of an area of a level texture a bump mapping level, as the Bump maps window does (<see cref="SetBumpArguments"/>, answering <see cref="SetBumpResult"/>).</summary>
    public const string SetBump = "textures.set-bump";
}
