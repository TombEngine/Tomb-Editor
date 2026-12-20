using System;
using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering.Preview;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombEditor.Rendering;

/// <summary>Shares the level's default bone poses between object drawing and hit testing.</summary>
public sealed class WadSceneGeometry
{
    private readonly Dictionary<WadMoveable, WadMoveablePose.Part[]> _poses = [];
    internal WadMeshPicker Picker { get; } = new();

    internal void Clear()
    {
        _poses.Clear();
        Picker.Clear();
    }

    internal ReadOnlySpan<WadMoveablePose.Part> GetPose(WadMoveable moveable, LevelSettings settings)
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

        var pose = WadMoveablePose.BuildDefaultPose(moveable, model, settings.GameVersion == TRVersion.Game.TombEngine);
        _poses.Add(moveable, pose);
        return pose;
    }
}
