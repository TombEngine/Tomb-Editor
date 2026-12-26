#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.WadConversion;

/// <summary>The mesh tree of a moveable as both compilers write it: four integers per bone after the root.</summary>
internal static class MeshTrees
{
    /// <summary>
    /// Appends the mesh tree of a moveable: for every bone after the root, the opcode that links it to its parent and its offset from the parent in
    /// whole world units with Y down. Where the moveable has a skin with as many bones, the offsets come from the skin's bones that
    /// <paramref name="takesSkinBone"/> allows, so the meshes sit where the skin puts them.
    /// </summary>
    /// <param name="meshTrees">The mesh tree list of the level.</param>
    /// <param name="moveable">The moveable.</param>
    /// <param name="skin">The skin of the moveable, or <see langword="null"/>.</param>
    /// <param name="takesSkinBone">Whether the bone with the given index takes its offset from the skin.</param>
    public static void Append(List<int> meshTrees, WadMoveable moveable, WadMoveable? skin, Func<int, bool> takesSkinBone)
    {
        for (int b = 1; b < moveable.Bones.Count; b++)
        {
            WadBone bone = moveable.Bones[b];

            if (skin is not null && skin.Bones.Count == moveable.Bones.Count && takesSkinBone(b))
                bone = skin.Bones[b];

            meshTrees.Add((int)moveable.Bones[b].OpCode);
            meshTrees.Add((int)bone.Translation.X);
            meshTrees.Add((int)-bone.Translation.Y);
            meshTrees.Add((int)bone.Translation.Z);
        }
    }
}
