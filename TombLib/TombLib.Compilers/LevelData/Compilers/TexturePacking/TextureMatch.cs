#nullable enable

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>An area on the pages that shows what a face asks for.</summary>
/// <param name="Parent">The parent area that holds it.</param>
/// <param name="Child">The area.</param>
/// <param name="Rotation">The number of corners to turn the face by (see <see cref="FaceCorners"/>).</param>
internal readonly record struct TextureMatch(ParentTextureArea Parent, ChildTextureArea Child, byte Rotation);
