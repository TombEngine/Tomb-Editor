#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>A sequence of animated textures as the level file lists it.</summary>
/// <param name="Origin">The animated texture set.</param>
/// <param name="Frames">The frames in the order they play.</param>
internal sealed record AnimatedSequence(AnimatedTextureSet Origin, IReadOnlyList<ChildTextureArea> Frames);
