#nullable enable

using System;
using TombLib.GeometryIO;

namespace TombLib.Wad.AnimationFiles;

/// <summary>
/// Converts the animations that the 3D importer reads from a model file, of which the animation editor imports one.
/// </summary>
public static class AnimationFile
{
    /// <summary>Converts an animation that the 3D importer read into a wad animation: its key frames, at a frame rate of one, ending at its last key frame.</summary>
    /// <param name="animation">The animation of the importer.</param>
    /// <returns>The wad animation.</returns>
    public static WadAnimation FromModel(IOAnimation animation)
    {
        var result = new WadAnimation { Name = animation.Name };

        foreach (var frame in animation.Frames)
        {
            var keyFrame = new WadKeyFrame { Offset = frame.Offset };

            foreach (var angle in frame.Angles)
                keyFrame.Angles.Add(new WadKeyFrameRotation { Rotations = angle });

            result.KeyFrames.Add(keyFrame);
        }

        result.EndFrame = (ushort)Math.Max(animation.Frames.Count - 1, 0);

        return result;
    }
}
