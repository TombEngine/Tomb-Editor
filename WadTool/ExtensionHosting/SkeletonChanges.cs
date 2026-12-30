#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Wad;
using TombLib.Wad.SkeletonEditing;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Gives a moveable another list of bones. It takes the steps that a user takes in the skeleton editor, so the key frames and the weights follow the bones in the same way.
/// </summary>
internal static class SkeletonChanges
{
    /// <summary>Checks which bones a list keeps.</summary>
    /// <param name="bones">The bones after the edit.</param>
    /// <param name="oldCount">The number of bones before it.</param>
    /// <exception cref="UnfitValueException">The list is empty, or a bone comes from none or from the same one as another.</exception>
    public static void Check(IReadOnlyList<SkeletonBone> bones, int oldCount)
    {
        if (bones.Count == 0)
            throw new UnfitValueException(nameof(SetMoveable.Bones), 0);

        var origins = new HashSet<int>();

        foreach (int origin in bones.Select(static bone => bone.Origin).OfType<int>())
        {
            if (origin < 0 || origin >= oldCount || !origins.Add(origin))
                throw new UnfitValueException(nameof(SkeletonBone.Origin), origin);
        }

        foreach (SkeletonBone bone in bones)
        {
            if (bone is { Origin: null, Mesh: null })
                throw new UnfitValueException(nameof(SkeletonBone.Mesh), bone.Name);

            if (!Enum.IsDefined(bone.Link))
                throw new UnfitValueException(nameof(SkeletonBone.Link), bone.Link);
        }
    }

    /// <summary>Changes the bones, with the key frames and the weights of the meshes. The meshes of the list are for the caller.</summary>
    /// <param name="moveable">The moveable, whose lists belong to it, but not what is in them.</param>
    /// <param name="bones">The bones after the edit, which <see cref="Check"/> has passed.</param>
    /// <exception cref="UnfitValueException">An offset does not fit.</exception>
    public static void Apply(WadMoveable moveable, IReadOnlyList<SkeletonBone> bones)
    {
        WadBone[] old = [.. moveable.Bones.Select(WadObjectEdits.CopyBone)];
        bool isReshaped = bones.Count != old.Length || bones.Where(static (bone, index) => bone.Origin != index).Any();

        moveable.Bones.Clear();
        moveable.Bones.AddRange(old);

        if (isReshaped)
        {
            // The steps change the key frames in place.
            WadAnimation[] animations = [.. moveable.Animations.Select(static animation => animation.Clone())];

            moveable.Animations.Clear();
            moveable.Animations.AddRange(animations);
            Reshape(moveable, old, bones);
        }

        for (int i = 0; i < bones.Count; i++)
        {
            WadBone bone = moveable.Bones[i];

            bone.Name = bones[i].Name;
            bone.OpCode = (WadLinkOpcode)bones[i].Link;

            if (bones[i].Offset != bone.Translation || bones[i].Origin is null)
                bone.Translation = CreateOffset(bones[i].Offset);
        }
    }

    private static void Reshape(WadMoveable moveable, WadBone[] old, IReadOnlyList<SkeletonBone> bones)
    {
        WadBone[] kept = [.. bones.Select(static bone => bone.Origin).OfType<int>().Select(origin => old[origin])];

        foreach (WadBone deleted in old.Reverse().Except(kept))
        {
            int index = moveable.Bones.IndexOf(deleted);
            int? parent = SkeletonEdits.GetParents(moveable.Bones.ConvertAll(static bone => bone.OpCode))[index];

            _ = SkeletonEdits.Remove(moveable.Bones, index, moveable.Animations);
            ChangeWeights(moveable, mesh => BoneWeights.Remove(mesh, index, parent));
        }

        for (int i = 0; i < kept.Length; i++)
        {
            int place = moveable.Bones.IndexOf(kept[i]);

            if (place == i)
                continue;

            SkeletonEdits.Swap(moveable.Bones, i, place, moveable.Animations);
            ChangeWeights(moveable, mesh => BoneWeights.Swap(mesh, i, place));
        }

        for (int i = 0; i < bones.Count; i++)
        {
            if (bones[i].Origin is not null)
                continue;

            ChangeWeights(moveable, mesh => BoneWeights.Insert(mesh, i));
            SkeletonEdits.Insert(moveable.Bones, i, new WadBone { Mesh = WadMesh.Empty }, moveable.Animations);
        }
    }

    private static void ChangeWeights(WadMoveable moveable, Func<WadMesh, WadMesh> change)
    {
        foreach (WadBone bone in moveable.Bones)
            bone.Mesh = change(bone.Mesh);

        if (moveable.Skin is { } skin)
            moveable.Skin = change(skin);
    }

    // The skeleton editor cuts the offsets too.
    private static Vector3 CreateOffset(Vector3 offset)
    {
        return new Vector3(Cut(offset.X), Cut(offset.Y), Cut(offset.Z));

        static float Cut(float value)
            => value >= short.MinValue && value <= short.MaxValue ? (int)value : throw new UnfitValueException(nameof(SkeletonBone.Offset), value);
    }
}
