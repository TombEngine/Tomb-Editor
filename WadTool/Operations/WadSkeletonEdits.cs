#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TombLib.Rendering.Preview;
using TombLib.Wad;
using TombLib.Wad.SkeletonEditing;

namespace WadTool.Operations;

/// <summary>The values of a bone that a command changes; a <see langword="null"/> member keeps the value.</summary>
/// <param name="Bone">The index of the bone.</param>
/// <param name="Name">The name.</param>
/// <param name="Link">How the bone links to the bones before it.</param>
/// <param name="X">The offset from the parent on X, in world units.</param>
/// <param name="Y">The offset from the parent on Y, in world units.</param>
/// <param name="Z">The offset from the parent on Z, in world units.</param>
internal sealed record BoneChange(int Bone, string? Name, WadLinkOpcode? Link, int? X, int? Y, int? Z);

/// <summary>
/// The changes of the skeleton of a moveable that the commands make without the skeleton editor: new instances of the moveable whose bones, and the rotations of its key frames with them, are
/// changed by the shared <see cref="SkeletonEdits"/> of the editor.
/// </summary>
/// <remarks>
/// The editor only warns about a skeleton in which a bone hangs on nothing; these edits refuse to make one. They also refuse to change the index of a bone that a vertex of
/// the skin or of a mesh is weighted to, because it would follow another bone then.
/// </remarks>
internal static class WadSkeletonEdits
{
    /// <summary>The most bones of a moveable that the bridge adds: the bones that the previews can pose.</summary>
    public const int MaxBones = WadMoveablePose.MaxBones;

    /// <summary>Computes the fingerprint of the bones of a moveable: their order, names, links, offsets and meshes.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Fingerprint(WadMoveable moveable)
    {
        var text = new StringBuilder();

        foreach (var bone in moveable.Bones)
        {
            _ = text.Append(bone.Name).Append('\n').Append((int)bone.OpCode)
                .Append(CultureInfo.InvariantCulture, $";{bone.Translation.X:R};{bone.Translation.Y:R};{bone.Translation.Z:R};")
                .Append(bone.Mesh.Name).Append('\n');
        }

        return WadObjectEdits.Fingerprint(text.ToString());
    }

    /// <summary>Checks a fingerprint that a command was given.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="fingerprint">The fingerprint, or <see langword="null"/> when the command was given none.</param>
    /// <exception cref="InvalidOperationException">The bones changed since the fingerprint was taken.</exception>
    public static void RequireFingerprint(WadMoveable moveable, string? fingerprint)
    {
        if (fingerprint is not null && !string.Equals(fingerprint, Fingerprint(moveable), StringComparison.Ordinal))
            throw new InvalidOperationException("The bones of the moveable " + moveable.Id.TypeId + " changed since they were read: read them again with object.get.");
    }

    /// <summary>Finds the parent of every bone of a moveable.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <returns>The index of the parent of each bone; see <see cref="SkeletonEdits.GetParents"/>.</returns>
    public static IReadOnlyList<int?> GetParents(WadMoveable moveable)
        => SkeletonEdits.GetParents(moveable.Bones.ConvertAll(static bone => bone.OpCode));

    /// <summary>Makes a copy of a moveable whose bones have other names, links or offsets.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="changes">The changes, one per bone.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing would change.</returns>
    /// <exception cref="ArgumentException">A bone does not exist or is named twice, a value is not valid, or a bone would hang on nothing.</exception>
    public static WadMoveable? WithBones(WadMoveable moveable, IReadOnlyList<BoneChange> changes)
    {
        if (changes.Count == 0)
            throw new ArgumentException("Name at least one bone to change.");

        if (changes.GroupBy(static change => change.Bone).FirstOrDefault(static same => same.Skip(1).Any()) is { } twice)
            throw new ArgumentException("Bone " + twice.Key + " is named twice.");

        var copy = WadObjectEdits.CopyMoveable(moveable);
        bool changed = false;
        bool relinked = false;

        foreach (var change in changes)
        {
            var source = moveable.Bones[WadObjectEdits.RequireBone(moveable, change.Bone)];

            if (change.Bone == 0 && change.Link is { } rootLink && rootLink != source.OpCode)
                throw new ArgumentException("Bone 0 is the root of the skeleton and has no link.");

            var bone = WadObjectEdits.CopyBone(source);

            Write(bone, change);

            relinked |= bone.OpCode != source.OpCode;
            changed |= bone.OpCode != source.OpCode || bone.Name != source.Name || bone.Translation != source.Translation;
            copy.Bones[change.Bone] = bone;
        }

        if (relinked)
            RequireConnected(copy);

        return changed ? copy : null;
    }

    /// <summary>Makes a copy of a moveable with one more bone, right after another one as the skeleton editor adds it. The new bone has no rotation in the key frames.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="after">The index of the bone that the new one follows.</param>
    /// <param name="mesh">The mesh of the new bone, which the copy owns.</param>
    /// <param name="values">The values of the new bone; the name and the link that the editor gives stand for those that are not given.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">The place or a value is not valid, the skeleton is full, the key frames are of another skeleton, or a bone would hang on nothing.</exception>
    /// <exception cref="InvalidOperationException">A mesh or the skin is weighted to a bone that would get another index.</exception>
    public static WadMoveable WithAdded(WadMoveable moveable, int after, WadMesh mesh, BoneChange values)
    {
        int index = WadObjectEdits.RequireBone(moveable, after) + 1;

        if (moveable.Bones.Count >= MaxBones)
            throw new ArgumentException("The moveable has " + moveable.Bones.Count + " bones, the most that a skeleton can have here.");

        RequireFreeOfWeights(moveable, index, moveable.Bones.Count - 1);

        var bone = new WadBone { Mesh = mesh, Name = "Bone_" + mesh.Name, OpCode = WadLinkOpcode.NotUseStack };
        var copy = CopyForStructure(moveable);

        Write(bone, values);
        SkeletonEdits.Insert(copy.Bones, index, bone, copy.Animations);
        RequireConnected(copy);

        return copy;
    }

    /// <summary>Makes a copy of a moveable without one of its bones, whose rotations leave the key frames.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="bone">The index of the bone.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">The bone does not exist or is the root, the key frames are of another skeleton, or a bone would hang on nothing.</exception>
    /// <exception cref="InvalidOperationException">A mesh or the skin is weighted to the bone, or to one that would get another index.</exception>
    public static WadMoveable WithRemoved(WadMoveable moveable, int bone)
    {
        RequireNotRoot(WadObjectEdits.RequireBone(moveable, bone), "removed");
        RequireFreeOfWeights(moveable, bone, moveable.Bones.Count - 1, moveable.Bones[bone].Mesh);

        var copy = CopyForStructure(moveable);

        SkeletonEdits.Remove(copy.Bones, bone, copy.Animations);
        RequireConnected(copy);

        return copy;
    }

    /// <summary>Makes a copy of a moveable in which a bone has another place in the list, as if the editor moved it up or down until it is there. Every bone keeps its link and its rotations.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="bone">The index of the bone.</param>
    /// <param name="to">The index that it gets.</param>
    /// <returns>The copy, or <see langword="null"/> when the bone is there already.</returns>
    /// <exception cref="ArgumentException">A place does not exist or is the one of the root, the key frames are of another skeleton, or a bone would hang on nothing.</exception>
    /// <exception cref="InvalidOperationException">A mesh or the skin is weighted to a bone that would get another index.</exception>
    public static WadMoveable? WithMoved(WadMoveable moveable, int bone, int to)
    {
        RequireNotRoot(WadObjectEdits.RequireBone(moveable, bone), "moved");
        RequireNotRoot(WadObjectEdits.RequireBone(moveable, to), "moved");

        if (bone == to)
            return null;

        RequireFreeOfWeights(moveable, Math.Min(bone, to), Math.Max(bone, to));

        var copy = CopyForStructure(moveable);
        int step = Math.Sign(to - bone);

        for (int i = bone; i != to; i += step)
            SkeletonEdits.Swap(copy.Bones, i, i + step, copy.Animations);

        RequireConnected(copy);

        return copy;
    }

    private static void Write(WadBone bone, BoneChange change)
    {
        if (change.Name is { } name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("The name of a bone must not be empty.");

            bone.Name = name.Trim();
        }

        if (change.Link is { } link)
        {
            if (!Enum.IsDefined(link))
                throw new ArgumentException("The link of a bone is notUseStack, pop, push or read.");

            bone.OpCode = link;
        }

        foreach (int? coordinate in new[] { change.X, change.Y, change.Z })
        {
            if (coordinate is < SkeletonEdits.MinimumOffset or > SkeletonEdits.MaximumOffset)
                throw new ArgumentException("The offset of a bone is from " + SkeletonEdits.MinimumOffset + " to " + SkeletonEdits.MaximumOffset + " world units, not " + coordinate + ".");
        }

        bone.Translation = new(change.X ?? bone.Translation.X, change.Y ?? bone.Translation.Y, change.Z ?? bone.Translation.Z);
    }

    // The bones that move change the rotations of every key frame, so the copy has key frames of its own.
    private static WadMoveable CopyForStructure(WadMoveable moveable)
    {
        foreach (var animation in moveable.Animations)
            WadKeyFrameEdits.RequireSkeleton(moveable, animation);

        var copy = WadObjectEdits.CopyMoveable(moveable);

        copy.Animations.Clear();
        copy.Animations.AddRange(moveable.Animations.Select(static animation => animation.Clone()));

        return copy;
    }

    private static void RequireNotRoot(int bone, string what)
    {
        if (bone == 0)
            throw new ArgumentException("Bone 0 is the root of the skeleton and cannot be " + what + ".");
    }

    private static void RequireConnected(WadMoveable moveable)
    {
        var parents = GetParents(moveable);

        for (int i = 1; i < parents.Count; i++)
        {
            if (parents[i] is null)
            {
                throw new ArgumentException("Bone " + i + " (" + moveable.Bones[i].Name + ") would hang on nothing: its link goes back to a bone that a push remembered, and none is left. "
                    + "Change the links with skeleton.setBones first, so that every pop and read has a push before it.");
            }
        }
    }

    // The weights of the vertices name the bones by their index, and nothing renames them.
    private static void RequireFreeOfWeights(WadMoveable moveable, int first, int last, WadMesh? leaving = null)
    {
        foreach (var mesh in moveable.Meshes.Append(moveable.Skin))
        {
            if (mesh is not { HasWeights: true } || ReferenceEquals(mesh, leaving))
                continue;

            if (mesh.VertexWeights.Any(weight => weight.Index.Zip(weight.Weight).Any(slot => slot.Second > 0.0f && slot.First >= first && slot.First <= last)))
            {
                throw new InvalidOperationException("The mesh \"" + mesh.Name + "\" of the moveable " + moveable.Id.TypeId + " is weighted to bones that would get another index or be gone, and it would "
                    + "follow the wrong bones then. Change its weights with mesh.setVertices first, or add bones at the end only.");
            }
        }
    }
}
