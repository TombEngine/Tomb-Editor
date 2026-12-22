#nullable enable

namespace TombLib.Wad.AnimationFiles;

/// <summary>One animation of an animation file.</summary>
/// <param name="Index">The index of the animation in the file, which <see cref="AnimationFile.Choose"/> takes.</param>
/// <param name="Name">The name of the animation in the file.</param>
/// <param name="Animation">The animation. Read from a model file it has only key frames: a frame rate of one and an end frame at its last key frame.</param>
/// <param name="HasProperties">
/// Whether the file carries the parameters of a wad animation (frame rate, state, next animation, velocities, state changes and commands), as the XML of the animation editor and the TRW
/// of WadMerger do; a model file carries only the key frames.
/// </param>
public sealed record AnimationFileEntry(int Index, string Name, WadAnimation Animation, bool HasProperties)
{
    /// <summary>Gets the number of bones that the key frames rotate: the number of rotations of the first key frame, or zero without key frames.</summary>
    public int BoneCount
        => Animation.KeyFrames.Count == 0 ? 0 : Animation.KeyFrames[0].Angles.Count;
}
