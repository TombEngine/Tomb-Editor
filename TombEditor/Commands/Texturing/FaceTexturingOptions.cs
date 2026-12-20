#nullable enable

namespace TombEditor.Commands.Texturing;

/// <summary>
/// How the texturing of the editor applies a texture to a face when a command gives it explicitly instead of the toolbar and the configuration of the user.
/// </summary>
/// <param name="UvFixer">Whether the texture is fitted to the shape of the face (the UV fixer of the toolbar): cut to the triangle of a triangular face and to the height of a wall face with a sloped edge.</param>
/// <param name="WarnAboutAttributes">Whether the editor shows its toast about a double-sided texture on a face that is not a portal.</param>
public readonly record struct FaceTexturingOptions(bool UvFixer, bool WarnAboutAttributes);
