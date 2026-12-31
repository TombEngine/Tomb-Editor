using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.Wad.Openings;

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
    private readonly Dictionary<IWadObject, LitModel> _litModels = [];
    private readonly Dictionary<WadMoveable, IReadOnlyList<OpeningLeaf>> _openings = [];
    private OpeningMoveables? _openingRules;
    internal WadMeshPicker Picker { get; } = new();

    internal void Clear()
    {
        _poses.Clear();
        _litModels.Clear();
        _openings.Clear();
        Picker.Clear();
    }

    internal ReadOnlySpan<WadMoveablePose.Part> GetPose(WadMoveable moveable, LevelSettings settings)
        => GetOrCreatePose(moveable, settings).Parts;

    internal BoundingBox GetPoseBounds(WadMoveable moveable, LevelSettings settings)
        => GetOrCreatePose(moveable, settings).Bounds;

    /// <summary>Gives the leaves of a door or a trapdoor and how they move when it opens, found once for each model.</summary>
    /// <param name="moveable">The model.</param>
    /// <param name="settings">The settings of the level, whose engine says how the slot is opened.</param>
    /// <returns>The leaves, or none when the slot does not open or the way it opens is not certain.</returns>
    internal IReadOnlyList<OpeningLeaf> GetOpening(WadMoveable moveable, LevelSettings settings)
    {
        var rules = settings.Engine.Objects.OpeningMoveables;

        // Another engine opens other slots.
        if (!ReferenceEquals(rules, _openingRules))
            _openings.Clear();

        _openingRules = rules;

        if (_openings.TryGetValue(moveable, out var known))
            return known;

        uint slot = moveable.Id.TypeId;
        IReadOnlyList<OpeningLeaf> leaves = [];

        if (rules.OpenStates.TryGetValue(slot, out var states))
            leaves = OpeningFinder.Find(moveable, states);
        else if (rules.OpenedByFirstAnimation.Contains(slot))
            leaves = OpeningFinder.FindOfFirstAnimation(moveable);

        _openings.Add(moveable, leaves);
        return leaves;
    }

    /// <summary>Gives the meshes of a moveable as the lights of the rooms light them, always the same instance for it.</summary>
    internal LitModel GetLitModel(WadMoveable moveable, LevelSettings settings)
    {
        if (_litModels.TryGetValue(moveable, out var known))
            return known;

        var pose = GetOrCreatePose(moveable, settings);
        var parts = Array.ConvertAll(pose.Parts, static part => new LitModel.Part(part.Mesh, part.Transform, IsLitByNormals(part)));
        var model = new LitModel(parts, LightCenterOf(moveable, pose));
        _litModels.Add(moveable, model);
        return model;
    }

    /// <summary>Gives the mesh of a static mesh as the lights of the rooms light it, always the same instance for it.</summary>
    internal LitModel GetLitModel(WadStatic item)
    {
        if (!_litModels.TryGetValue(item, out var model))
        {
            model = new LitModel([new LitModel.Part(item.Mesh, Matrix4x4.Identity, item.Mesh.LightingType == WadMeshLightingType.Normals)], Vector3.Zero);
            _litModels.Add(item, model);
        }

        return model;
    }

    /// <summary>Tells whether the light of a mesh of a moveable comes from the room and not from the colors of its vertices.</summary>
    internal static bool IsLitByNormals(in WadMoveablePose.Part part)
        => part.IsSkin || part.Mesh.LightingType == WadMeshLightingType.Normals;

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

    // The games take the light at the center of the box that the first frame has in the level file.
    private static Vector3 LightCenterOf(WadMoveable moveable, Pose pose)
    {
        if (moveable.Animations is [{ KeyFrames: [var frame, ..] }, ..] && frame.BoundingBox.Size != Vector3.Zero)
            return frame.BoundingBox.Center;

        return pose.Parts.Length > 0 ? pose.Bounds.Center : Vector3.Zero;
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

        var pose = new Pose(WadMoveablePose.BuildDefaultPose(moveable, model, settings.Engine.Wads.HasSkinnedMeshes));
        _poses.Add(moveable, pose);
        return pose;
    }
}
