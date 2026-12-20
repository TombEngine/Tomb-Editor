#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering.Preview;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombEditor.Rendering;

/// <summary>Shares the level's default bone poses between object drawing and hit testing.</summary>
public sealed class WadSceneGeometry
{
    internal readonly record struct Part(WadMesh Mesh, Matrix4x4 Transform);

    private readonly Dictionary<WadMoveable, Part[]> _poses = [];
    internal WadMeshPicker Picker { get; } = new();

    internal void Clear()
    {
        _poses.Clear();
        Picker.Clear();
    }

    internal ReadOnlySpan<Part> GetPose(WadMoveable moveable, LevelSettings settings)
    {
        if (_poses.TryGetValue(moveable, out var cached))
            return cached;

        var model = moveable;

        // A skin supplies the geometry. Its hierarchy and animations can differ from Lara's.
        if (moveable.Id == WadMoveableId.Lara)
        {
            var id = new WadMoveableId(TrCatalog.GetMoveableSkin(settings.GameVersion, moveable.Id.TypeId));
            var skin = settings.WadTryGetMoveable(id);

            if (skin is not null && skin.Bones.Count == moveable.Bones.Count)
                model = skin;
        }

        WadKeyFrame? frame = moveable.Animations.Count > 0 && moveable.Animations[0].KeyFrames.Count > 0
            ? moveable.Animations[0].KeyFrames[0]
            : null;
        var transforms = WadMoveablePose.ComputeBoneTransforms(moveable, frame);
        var bones = model.Bones;
        var skinMesh = settings.GameVersion == TRVersion.Game.TombEngine ? model.Skin : null;
        if (skinMesh is { VertexPositions.Count: 0 })
            skinMesh = null;

        var parts = new List<Part>(bones.Count + (skinMesh is null ? 0 : 1));

        if (skinMesh is not null)
            parts.Add(new Part(WadMoveablePose.BakeSkin(moveable, skinMesh, transforms), Matrix4x4.Identity));

        for (int i = 0; i < bones.Count; i++)
        {
            if (bones[i].Mesh is { } mesh && (skinMesh is null || !mesh.Hidden))
                parts.Add(new Part(mesh, transforms[i]));
        }

        var pose = parts.ToArray();
        _poses.Add(moveable, pose);
        return pose;
    }
}
