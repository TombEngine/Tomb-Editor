#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData.Lighting;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Does to a static what the static editor does when it is accepted.
/// </summary>
internal static class StaticChanges
{
    // The limits of the fields of the editor.
    private const int MaxAmbientLight = 255;
    private const float MaxRadius = 256.0f;
    private const float MaxStrength = 128.0f;

    /// <summary>Changes a static.</summary>
    /// <param name="edited">The static to change, whose mesh belongs to others unless it is new.</param>
    /// <param name="old">The static before the edit, or <see langword="null"/> for a new one.</param>
    /// <param name="change">What to change.</param>
    /// <param name="lighting">How the mesh is lit after the edit, or <see langword="null"/> when nothing changes that.</param>
    /// <param name="mesh">The new mesh, which belongs to the static, or <see langword="null"/> to keep the old one.</param>
    /// <exception cref="UnfitValueException">A value does not fit.</exception>
    public static void Apply(WadStatic edited, WadStatic? old, SetStatic change, WadLighting? lighting, WadMesh? mesh)
    {
        MeshTransform transform = GetTransform(change.Placement);
        bool isRelit = !change.KeepColors && (change.Lights is not null || change.AmbientLight is not null);

        if (mesh is not null)
        {
            edited.Mesh = mesh;

            // Another mesh has its own original size.
            edited.ScaleNote = null;
        }
        else if (isRelit || !transform.IsNone)
        {
            edited.Mesh = edited.Mesh.Clone();
        }

        SetValues(edited, change);

        if (change.FitBoxes || (mesh is not null && (old is null || !change.KeepBoxes)))
            edited.VisibilityBox = edited.CollisionBox = edited.Mesh.CalculateBoundingBox(transform.Vertices);

        if (change.VisibilityBox is { } visibilityBox)
            edited.VisibilityBox = StaticBox.InGameOrder(WadValues.CreateBox(visibilityBox, nameof(change.VisibilityBox)));

        if (change.CollisionBox is { } collisionBox)
            edited.CollisionBox = StaticBox.InGameOrder(WadValues.CreateBox(collisionBox, nameof(change.CollisionBox)));

        // A mesh that is lit by its normals has no colors of its own to change.
        if (isRelit && (lighting is { } next ? next is WadLighting.VertexColors : edited.Mesh.LightingType == WadMeshLightingType.VertexColors))
            StaticLighting.Apply(edited, transform.Vertices, transform.Normals);

        WadScaleMemory.Transform(old ?? edited, edited, transform);
    }

    private static void SetValues(WadStatic edited, SetStatic change)
    {
        edited.Shatter = change.Shatters ?? edited.Shatter;

        if (change.ShatterSound is { } sound)
            edited.ShatterSoundID = WadValues.Require(sound, -1, short.MaxValue, nameof(change.ShatterSound), edited.ShatterSoundID);

        if (change.Flags is { } flags)
            edited.Flags = (short)WadValues.Require(flags, short.MinValue, short.MaxValue, nameof(change.Flags));

        if (change.AmbientLight is { } ambientLight)
            edited.AmbientLight = (short)WadValues.Require(ambientLight, 0, MaxAmbientLight, nameof(change.AmbientLight), edited.AmbientLight);

        if (change.Lights is { } lights)
            edited.Lights = CreateLights(lights, edited.Lights);
    }

    private static List<WadLight> CreateLights(IReadOnlyList<StaticLight> lights, IReadOnlyList<WadLight> old)
    {
        // What is there already can stay, whatever it is.
        HashSet<StaticLight> known = [.. old.Select(static light => new StaticLight(light.Position, light.Radius, light.Intensity))];

        foreach (StaticLight light in lights.Where(light => !known.Contains(light)))
        {
            _ = WadValues.RequireFinite(light.Position, nameof(light.Position));

            if (!(light.Radius >= 0.0f && light.Radius <= MaxRadius))
                throw new UnfitValueException(nameof(light.Radius), light.Radius);

            if (!(MathF.Abs(light.Strength) <= MaxStrength))
                throw new UnfitValueException(nameof(light.Strength), light.Strength);
        }

        return [.. lights.Select(static light => new WadLight(light.Position, light.Radius, light.Strength))];
    }

    private static MeshTransform GetTransform(MeshPlacement? placement)
    {
        if (placement is null)
            return new MeshTransform(Vector3.One, Vector3.Zero, Vector3.Zero);

        Vector3 scale = WadValues.RequireFinite(placement.Scale, nameof(placement.Scale));

        if (scale.X <= 0.0f || scale.Y <= 0.0f || scale.Z <= 0.0f)
            throw new UnfitValueException(nameof(placement.Scale), scale);

        return new MeshTransform(
            scale,
            WadValues.RequireFinite(placement.Rotation, nameof(placement.Rotation)) * (MathF.PI / 180.0f),
            WadValues.RequireFinite(placement.Position, nameof(placement.Position)));
    }
}
