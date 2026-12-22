#nullable enable

using System.Collections.Generic;

namespace TombLib.Wad.SkeletonEditing;

/// <summary>
/// The edits of the list of the bones of a moveable that the skeleton editor makes: a bone is added, removed or swapped with another one, and the rotations of the key frames follow it. Each
/// edit changes the list and the key frames in place; the caller gives its own copies.
/// </summary>
/// <remarks>
/// A key frame holds a rotation per bone, in the order of the bones, so an edit of the list alone would give every bone behind the place the rotation of another one. A key frame that has no
/// rotation at the place, because its animation was made for a smaller skeleton, stays as it is.
/// </remarks>
public static class SkeletonEdits
{
    /// <summary>The smallest coordinate of the offset of a bone, as the skeleton editor allows it.</summary>
    public const int MinimumOffset = short.MinValue;

    /// <summary>The largest coordinate of the offset of a bone, as the skeleton editor allows it.</summary>
    public const int MaximumOffset = short.MaxValue;

    /// <summary>Adds a bone. In every key frame it has no rotation, and the bones behind it keep theirs.</summary>
    /// <typeparam name="TBone">What the caller holds for a bone.</typeparam>
    /// <param name="bones">The bones, in their order.</param>
    /// <param name="index">The index that the new bone gets.</param>
    /// <param name="bone">The new bone.</param>
    /// <param name="animations">The animations of the moveable.</param>
    public static void Insert<TBone>(IList<TBone> bones, int index, TBone bone, IEnumerable<WadAnimation> animations)
    {
        bones.Insert(index, bone);

        foreach (var keyFrame in KeyFrames(animations))
        {
            if (index <= keyFrame.Angles.Count)
                keyFrame.Angles.Insert(index, new WadKeyFrameRotation());
        }
    }

    /// <summary>Removes a bone, and its rotation from every key frame.</summary>
    /// <typeparam name="TBone">What the caller holds for a bone.</typeparam>
    /// <param name="bones">The bones, in their order.</param>
    /// <param name="index">The index of the bone.</param>
    /// <param name="animations">The animations of the moveable.</param>
    public static void Remove<TBone>(IList<TBone> bones, int index, IEnumerable<WadAnimation> animations)
    {
        bones.RemoveAt(index);

        foreach (var keyFrame in KeyFrames(animations))
        {
            if (index < keyFrame.Angles.Count)
                keyFrame.Angles.RemoveAt(index);
        }
    }

    /// <summary>Swaps two bones, and their rotations in every key frame. Each bone keeps its link, so the shape of the tree can change.</summary>
    /// <typeparam name="TBone">What the caller holds for a bone.</typeparam>
    /// <param name="bones">The bones, in their order.</param>
    /// <param name="first">The index of one bone.</param>
    /// <param name="second">The index of the other bone.</param>
    /// <param name="animations">The animations of the moveable.</param>
    public static void Swap<TBone>(IList<TBone> bones, int first, int second, IEnumerable<WadAnimation> animations)
    {
        (bones[first], bones[second]) = (bones[second], bones[first]);

        foreach (var keyFrame in KeyFrames(animations))
        {
            if (first < keyFrame.Angles.Count && second < keyFrame.Angles.Count)
                (keyFrame.Angles[first], keyFrame.Angles[second]) = (keyFrame.Angles[second], keyFrame.Angles[first]);
        }
    }

    /// <summary>
    /// Finds the parent of every bone from the links, as the game walks them with a stack: a bone without a stack operation hangs on the bone before it, push remembers that bone first, pop
    /// goes back to the bone that was remembered last, and read does the same and keeps it remembered.
    /// </summary>
    /// <param name="links">The links of the bones, in the order of the bones; the link of the first bone, the root, has no meaning.</param>
    /// <returns>The index of the parent of each bone, or <see langword="null"/> for the root and for a bone whose pop or read finds nothing remembered: that bone hangs on nothing.</returns>
    public static IReadOnlyList<int?> GetParents(IReadOnlyList<WadLinkOpcode> links)
    {
        var parents = new int?[links.Count];
        var remembered = new Stack<int>();

        for (int i = 1; i < links.Count; i++)
        {
            parents[i] = links[i] switch
            {
                WadLinkOpcode.Pop => remembered.TryPop(out int popped) ? popped : null,
                WadLinkOpcode.Read => remembered.TryPeek(out int read) ? read : null,
                _ => i - 1
            };

            if (links[i] == WadLinkOpcode.Push)
                remembered.Push(i - 1);
        }

        return parents;
    }

    private static IEnumerable<WadKeyFrame> KeyFrames(IEnumerable<WadAnimation> animations)
    {
        foreach (var animation in animations)
        {
            foreach (var keyFrame in animation.KeyFrames)
                yield return keyFrame;
        }
    }
}
