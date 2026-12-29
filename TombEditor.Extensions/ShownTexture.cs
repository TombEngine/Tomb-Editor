using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// The texture at a place of the 3D view.
/// </summary>
/// <param name="Texture">The texture of the face, one without a file (<see cref="PickedTexture.File"/>) for an invisible face.</param>
/// <param name="Pixel">The place in the file of the texture, in pixels from the top left. Without a file it means nothing.</param>
[Experimental(ExperimentalTypes.Tools)]
public sealed record ShownTexture(PickedTexture Texture, Vector2 Pixel);
