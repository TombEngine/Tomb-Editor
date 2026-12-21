using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombEditor.Rendering;

/// <summary>Shares the level's default bone poses between object drawing and hit testing.</summary>
public sealed class WadSceneGeometry
{
    private sealed class Pose(WadMoveablePose.Part[] parts)
    {
        public readonly WadMoveablePose.Part[] Parts = parts;
        private BoundingBox? _bounds;

        public BoundingBox Bounds => _bounds ??= CalculateBounds();

        private BoundingBox CalculateBounds()
        {
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);

            foreach (var part in Parts)
            {
                foreach (var vertex in part.Mesh.VertexPositions)
                {
                    var position = Vector3.Transform(vertex, part.Transform);
                    min = Vector3.Min(min, position);
                    max = Vector3.Max(max, position);
                }
            }

            // Allow for rounding when the ray grazes a transformed face.
            return new BoundingBox(min - Vector3.One, max + Vector3.One);
        }
    }

    private readonly Dictionary<WadMoveable, Pose> _poses = [];
    internal WadMeshPicker Picker { get; } = new();

    internal void Clear()
    {
        _poses.Clear();
        Picker.Clear();
    }

    internal ReadOnlySpan<WadMoveablePose.Part> GetPose(WadMoveable moveable, LevelSettings settings)
        => GetOrCreatePose(moveable, settings).Parts;

    internal BoundingBox GetPoseBounds(WadMoveable moveable, LevelSettings settings)
        => GetOrCreatePose(moveable, settings).Bounds;

    internal bool TryPick(WadMoveable moveable, LevelSettings settings, Matrix4x4 transform, Ray ray, ref float nearest,
        bool hideTransparentFaces = false, bool bilinearFilter = false)
    {
        var pose = GetOrCreatePose(moveable, settings);
        if (pose.Parts.Length == 1)
        {
            var part = pose.Parts[0];
            return Picker.TryPick(part.Mesh, part.Transform * transform, ray, ref nearest, hideTransparentFaces, bilinearFilter);
        }

        if (pose.Parts.Length == 0 || !ray.TryToLocal(transform, out var local, out float scale))
            return false;

        float limit = nearest * scale;

        if (!Collision.RayIntersectsBox(local, pose.Bounds, out float entry) || entry >= limit)
            return false;

        bool hit = false;

        foreach (var part in pose.Parts)
            hit |= Picker.TryPick(part.Mesh, part.Transform, local, ref limit, hideTransparentFaces, bilinearFilter);

        if (hit)
            nearest = limit / scale;

        return hit;
    }

    private Pose GetOrCreatePose(WadMoveable moveable, LevelSettings settings)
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

        var pose = new Pose(WadMoveablePose.BuildDefaultPose(moveable, model, settings.GameVersion == TRVersion.Game.TombEngine));
        _poses.Add(moveable, pose);
        return pose;
    }
}
