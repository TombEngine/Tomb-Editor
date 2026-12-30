#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>What the animation editor does with the list of the animations of a moveable, without the editor.</summary>
internal static class WadAnimationEdits
{
    /// <summary>The largest end frame that the animation editor accepts.</summary>
    public const int MaxEndFrame = 32767;

    /// <summary>Makes an animation of one key frame in the rest pose, as the Add button of the animation editor does.</summary>
    /// <param name="moveable">The moveable, whose bones give the number of the rotations.</param>
    /// <param name="name">The name.</param>
    /// <returns>The animation.</returns>
    public static WadAnimation CreateRestPose(WadMoveable moveable, string name)
    {
        var animation = new WadAnimation { FrameRate = 1, Name = name };
        var keyFrame = new WadKeyFrame();

        foreach (var _ in moveable.Bones)
            keyFrame.Angles.Add(new WadKeyFrameRotation());

        animation.KeyFrames.Add(keyFrame);

        return animation;
    }

    /// <summary>Deletes animations from a list. The links to the later ones follow (<see cref="MoveLinksDown"/>).</summary>
    /// <param name="animations">The list, which gets copies of the animations whose links can change.</param>
    /// <param name="deleted">The indices of the animations to delete.</param>
    public static void Delete(List<WadAnimation> animations, IEnumerable<int> deleted)
    {
        int[] indices = [.. deleted.OrderDescending()];

        foreach (int index in indices)
            animations.RemoveAt(index);

        for (int i = 0; i < animations.Count; i++)
        {
            animations[i] = CopyLinks(animations[i]);

            foreach (int index in indices)
                MoveLinksDown(animations[i], index);
        }
    }

    /// <summary>Lets the links of an animation follow the deletion of another one, whose number the next one gets. A link to the deleted animation itself stays.</summary>
    /// <param name="animation">The animation, which is changed.</param>
    /// <param name="deleted">The index that the deleted animation had.</param>
    public static void MoveLinksDown(WadAnimation animation, int deleted)
    {
        if (animation.NextAnimation > deleted)
            animation.NextAnimation--;

        foreach (WadAnimDispatch dispatch in animation.StateChanges.SelectMany(static change => change.Dispatches))
        {
            if (dispatch.NextAnimation > deleted)
                dispatch.NextAnimation--;
        }
    }

    /// <summary>Copies an animation whose links change. The copy shares the key frames and the commands, which have none.</summary>
    /// <param name="animation">The animation.</param>
    /// <returns>The copy.</returns>
    public static WadAnimation CopyLinks(WadAnimation animation)
    {
        WadAnimation copy = animation.CloneParameters();

        copy.KeyFrames.AddRange(animation.KeyFrames);
        copy.AnimCommands.AddRange(animation.AnimCommands);
        copy.StateChanges.AddRange(animation.StateChanges.Select(static change => change.Clone()));

        return copy;
    }
}
