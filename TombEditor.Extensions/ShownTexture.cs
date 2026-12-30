using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// The texture at a place of the 3D view.
/// </summary>
/// <remarks>
/// On an added face it is what the triangle or quad under the mouse shows. For a bent quad that is the half under the mouse, and for a face without a texture of its own a part of the texture of the
/// sector. A tool that wants the whole texture reads the set (<see cref="ILevelAddedFaces"/>) and takes the face at <see cref="AddedFaceHit.Index"/>, or the texture of the sector.
/// </remarks>
/// <param name="Texture">The texture of the face, one without a file (<see cref="PickedTexture.File"/>) for an invisible face.</param>
/// <param name="Pixel">
/// The place in the file of the texture, in pixels from the top left. Without a file it means nothing. A texture that is animated has the picture that the face was given, and not the one that the view
/// shows at the moment.
/// </param>
[Experimental(ExperimentalTypes.Tools)]
public sealed record ShownTexture(PickedTexture Texture, Vector2 Pixel);
