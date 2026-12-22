#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Lighting;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.MeshEditing;

namespace WadTool.Operations;

/// <summary>A mesh of an object: the mesh of a static, the mesh of a bone of a moveable, or the skin of a moveable.</summary>
/// <param name="Id">The object.</param>
/// <param name="Bone">The bone of a moveable, or <see langword="null"/> for a static and for a skin.</param>
/// <param name="Skin">Whether the mesh is the skin of a moveable.</param>
internal sealed record MeshTarget(IWadObjectId Id, int? Bone, bool Skin);

/// <summary>What a command writes on faces; a <see langword="null"/> member keeps what each face has.</summary>
/// <param name="Texture">The texture and its area.</param>
/// <param name="DoubleSided">Whether the face is drawn from both sides.</param>
/// <param name="BlendMode">The blend mode.</param>
/// <param name="Shine">The sheen, from 0 to 63.</param>
internal sealed record FaceChange(TextureArea? Texture, bool? DoubleSided, BlendMode? BlendMode, int? Shine);

/// <summary>What a command writes on vertices; a <see langword="null"/> member keeps what each vertex has.</summary>
/// <param name="Shade">The shade, each channel from 0 to 1.</param>
/// <param name="Glow">The strength of the glow effect, from 0 to 63.</param>
/// <param name="Move">The strength of the move effect, from 0 to 63.</param>
/// <param name="Weights">The bones that move the vertex, with their weights.</param>
internal sealed record VertexChange(Vector3? Shade, int? Glow, int? Move, IReadOnlyList<(int Bone, float Weight)>? Weights);

/// <summary>What a command changes of a mesh as a whole; a <see langword="null"/> member keeps the value.</summary>
/// <param name="Hidden">Whether the game leaves the mesh out.</param>
/// <param name="Sphere">The bounding sphere.</param>
/// <param name="FitSphere">Whether the bounding sphere is calculated from the vertices.</param>
/// <param name="WeightedNormals">Whether the normals are calculated again: weighted by the faces, or as their average.</param>
/// <param name="ShadesToEffects">Whether the shades of the legacy engines become vertex effects; a mesh without shades keeps its effects.</param>
internal sealed record MeshChange(bool? Hidden, BoundingSphere? Sphere, bool FitSphere, bool? WeightedNormals, bool ShadesToEffects);

/// <summary>
/// The changes of a single mesh that the commands make without the mesh editor: copies of the mesh, changed by the edits that the editor shares (<see cref="MeshFaceEdits"/>,
/// <see cref="MeshVertexEdits"/>) within the ranges that its controls allow, and the lights of a static.
/// </summary>
internal static class WadMeshEdits
{
    /// <summary>The largest strength of a sheen and of a vertex effect.</summary>
    public const int MaxStrength = 63;

    /// <summary>The largest distance of a bounding sphere, and its largest radius.</summary>
    public const float MaxSphere = 1000000.0f;

    /// <summary>The most lights that a command gives a static; the static editor has no limit, but each light lights every vertex.</summary>
    public const int MaxLights = 64;

    /// <summary>The largest radius of a light, in sectors.</summary>
    public const float MaxLightRadius = 256.0f;

    /// <summary>The largest intensity of a light; a negative one darkens.</summary>
    public const float MaxLightIntensity = 128.0f;

    /// <summary>Gets the mesh that a target names.</summary>
    /// <param name="wadObject">The object of the target.</param>
    /// <param name="target">The target.</param>
    /// <returns>The mesh.</returns>
    /// <exception cref="ArgumentException">The object has no such mesh.</exception>
    public static WadMesh GetMesh(IWadObject wadObject, MeshTarget target)
    {
        if (!target.Skin)
            return WadObjectEdits.GetMesh(wadObject, target.Bone);

        if (target.Bone is not null)
            throw new ArgumentException("Give the bone or the skin, not both.");

        return wadObject is WadMoveable { Skin: { } skin } ? skin : throw new ArgumentException("The object has no skin; only a moveable can have one, and object.get tells whether it does.");
    }

    /// <summary>Makes a copy of an object with an edited mesh in the place of the target. Its boxes and offsets stay.</summary>
    /// <param name="wadObject">The object.</param>
    /// <param name="target">The target, which <see cref="GetMesh"/> found.</param>
    /// <param name="mesh">The edited mesh.</param>
    /// <returns>The copy.</returns>
    public static IWadObject WithMesh(IWadObject wadObject, MeshTarget target, WadMesh mesh)
    {
        if (wadObject is WadStatic wadStatic)
        {
            var staticCopy = WadObjectEdits.CopyStatic(wadStatic);
            staticCopy.Mesh = mesh;

            return staticCopy;
        }

        var moveable = (WadMoveable)wadObject;
        var copy = WadObjectEdits.CopyMoveable(moveable);

        if (target.Skin)
        {
            copy.Skin = mesh;
        }
        else
        {
            int index = WadObjectEdits.RequireBone(moveable, target.Bone);

            copy.Bones[index] = WadObjectEdits.CopyBone(moveable.Bones[index]);
            copy.Bones[index].Mesh = mesh;
        }

        return copy;
    }

    /// <summary>Computes the fingerprint of the vertices and the faces of a mesh.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Fingerprint(WadMesh mesh)
        => WadObjectEdits.Fingerprint(mesh.Hash.HashLow.ToString("x16") + mesh.Hash.HashHigh.ToString("x16"));

    /// <summary>Checks a fingerprint that a command was given.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="fingerprint">The fingerprint, or <see langword="null"/> when the command was given none.</param>
    /// <exception cref="InvalidOperationException">The mesh changed since the fingerprint was taken.</exception>
    public static void RequireFingerprint(WadMesh mesh, string? fingerprint)
    {
        if (fingerprint is not null && !string.Equals(fingerprint, Fingerprint(mesh), StringComparison.Ordinal))
            throw new InvalidOperationException("The mesh changed since it was read: read it again with mesh.getFaces or mesh.getVertices.");
    }

    /// <summary>Gets the blend modes that the mesh editor offers for a game version.</summary>
    /// <param name="version">The game version of the wad.</param>
    /// <returns>The blend modes, in the order of the editor.</returns>
    public static IReadOnlyList<BlendMode> BlendModes(TRVersion.Game version)
        => [.. TextureExtensions.BlendModeUserNames(version).Select(static (_, index) => TextureExtensions.ToBlendMode(index))];

    /// <summary>Makes a copy of a mesh whose faces have other attributes or another texture.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="faces">The indices of the faces, or <see langword="null"/> for all.</param>
    /// <param name="change">What to write on them.</param>
    /// <param name="version">The game version of the wad, which has its own blend modes.</param>
    /// <returns>The copy with the number of faces that changed, or <see langword="null"/> when none would.</returns>
    /// <exception cref="ArgumentException">There is nothing to write, a face does not exist, or a value is not valid.</exception>
    public static (WadMesh Mesh, int Changed)? WithFaces(WadMesh mesh, IReadOnlyList<int>? faces, FaceChange change, TRVersion.Game version)
    {
        if (change is { Texture: null, DoubleSided: null, BlendMode: null, Shine: null })
            throw new ArgumentException("Give at least one of texture, doubleSided, blendMode and shine.");

        if (change.Shine is < 0 or > MaxStrength)
            throw new ArgumentException("The shine of a face is from 0 to " + MaxStrength + ", not " + change.Shine + ".");

        if (change.BlendMode is { } blendMode && !BlendModes(version).Contains(blendMode))
            throw new ArgumentException("The meshes of a wad for " + version + " have the blend modes " + string.Join(", ", BlendModes(version)) + ", not " + blendMode + ".");

        var copy = mesh.Clone();
        int changed = 0;

        foreach (int index in RequireIndices(faces, mesh.Polys.Count, "face"))
        {
            var face = mesh.Polys[index];
            var attributes = new FaceAttributes(
                change.Shine is not null,
                (byte)(change.Shine ?? 0),
                true,
                change.BlendMode ?? face.Texture.BlendMode,
                change.DoubleSided ?? face.Texture.DoubleSided);

            copy.Polys[index] = MeshFaceEdits.Paint(face, attributes, change.Texture is null ? FaceTextureEdit.Keep : FaceTextureEdit.Assign, change.Texture ?? default);

            if (!copy.Polys[index].Equals(face))
                changed++;
        }

        return changed == 0 ? null : (copy, changed);
    }

    /// <summary>Makes a copy of a mesh whose vertices have another shade, other effects or other weights. The list that is written is made first when the mesh lacks it, with values that change nothing.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="vertices">The indices of the vertices, or <see langword="null"/> for all.</param>
    /// <param name="change">What to write on them.</param>
    /// <param name="boneCount">The number of bones that a weight can name; zero for a mesh without a skeleton.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing would change.</returns>
    /// <exception cref="ArgumentException">There is nothing to write, a vertex does not exist, or a value is not valid.</exception>
    public static WadMesh? WithVertices(WadMesh mesh, IReadOnlyList<int>? vertices, VertexChange change, int boneCount)
    {
        if (change is { Shade: null, Glow: null, Move: null, Weights: null })
            throw new ArgumentException("Give at least one of shade, glow, move and weights.");

        if (change.Glow is < 0 or > MaxStrength || change.Move is < 0 or > MaxStrength)
            throw new ArgumentException("The glow and the move of a vertex are from 0 to " + MaxStrength + ".");

        if (change.Shade is { } color && !new[] { color.X, color.Y, color.Z }.All(static channel => channel is >= 0.0f and <= 1.0f))
            throw new ArgumentException("The channels of a shade are from 0 to 1.");

        MeshVertexWeight? weight = change.Weights is null ? null : ToWeight(change.Weights, boneCount);
        var indices = RequireIndices(vertices, mesh.VertexPositions.Count, "vertex");
        var copy = mesh.Clone();

        AddMissingData(copy, change);

        foreach (int index in indices)
        {
            if (change.Shade is { } shade)
                copy.VertexColors[index] = shade;

            if (change is not { Glow: null, Move: null })
            {
                var effects = copy.VertexAttributes[index];
                copy.VertexAttributes[index] = new VertexAttributes { Glow = change.Glow ?? effects.Glow, Move = change.Move ?? effects.Move };
            }

            if (weight is { } slots)
                MeshVertexEdits.SetWeight(copy, index, slots);
        }

        return copy.Hash == mesh.Hash ? null : copy;
    }

    /// <summary>Makes a copy of a mesh with another hidden flag, bounding sphere, normals or effects.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="change">The changes.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing would change.</returns>
    /// <exception cref="ArgumentException">There is nothing to change, or a value is not valid.</exception>
    public static WadMesh? WithProperties(WadMesh mesh, MeshChange change)
    {
        if (change is { Hidden: null, Sphere: null, FitSphere: false, WeightedNormals: null, ShadesToEffects: false })
            throw new ArgumentException("Give at least one of hidden, sphere, fitSphere, normals and shadesToEffects.");

        if (change.Sphere is not null && change.FitSphere)
            throw new ArgumentException("Give the sphere or fit it to the mesh, not both.");

        if ((change.FitSphere || change.WeightedNormals is not null) && mesh.VertexPositions.Count == 0)
            throw new ArgumentException("The mesh has no vertices, so nothing can be calculated from them.");

        if (change.Sphere is { } sphere)
        {
            if (!new[] { sphere.Center.X, sphere.Center.Y, sphere.Center.Z }.All(static value => MathF.Abs(value) <= MaxSphere) || sphere.Radius is not (>= 0.0f and <= MaxSphere))
                throw new ArgumentException("The center of a bounding sphere is at most " + MaxSphere + " world units away on each axis, and its radius is from 0 to " + MaxSphere + ".");
        }

        var copy = mesh.Clone();

        copy.Hidden = change.Hidden ?? mesh.Hidden;
        copy.BoundingSphere = change.FitSphere ? mesh.CalculateBoundingSphere() : change.Sphere ?? mesh.BoundingSphere;

        if (change.WeightedNormals is { } weighted)
            copy.CalculateNormals(weighted);

        // The conversion drops the shades, so a second one would only wipe the effects that the first one made.
        if (change.ShadesToEffects && copy.HasColors)
            MeshVertexEdits.ConvertShadesToEffects(copy);

        return copy.Hidden == mesh.Hidden && copy.Hash == mesh.Hash ? null : copy;
    }

    /// <summary>Makes a copy of a static with other lights and lights the vertices of its mesh from them, as the static editor does.</summary>
    /// <param name="wadStatic">The static.</param>
    /// <param name="lights">The lights, which replace the ones that it has.</param>
    /// <param name="ambientLight">The ambient light, from 0 to 255, or <see langword="null"/> to keep it.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing would change.</returns>
    /// <exception cref="ArgumentException">A value is not valid, or there are too many lights.</exception>
    /// <exception cref="InvalidOperationException">The mesh is lit by its normals, so it has no use for lights.</exception>
    public static WadStatic? WithLights(WadStatic wadStatic, IReadOnlyList<WadLight> lights, int? ambientLight)
    {
        if (wadStatic.Mesh.LightingType != WadMeshLightingType.VertexColors)
            throw new InvalidOperationException("The mesh of the static has dynamic lighting (normals), which uses no lights of its own: convert it with lighting.toVertexColors first.");

        if (lights.Count > MaxLights)
            throw new ArgumentException("Give at most " + MaxLights + " lights; there are " + lights.Count + ".");

        if (ambientLight is < 0 or > 255)
            throw new ArgumentException("The ambient light is from 0 to 255, not " + ambientLight + ".");

        foreach (var light in lights)
        {
            if (!float.IsFinite(light.Position.X) || !float.IsFinite(light.Position.Y) || !float.IsFinite(light.Position.Z))
                throw new ArgumentException("The position of a light must be finite numbers.");

            if (light.Radius is not (>= 0.0f and <= MaxLightRadius) || light.Intensity is not (>= -MaxLightIntensity and <= MaxLightIntensity))
                throw new ArgumentException("The radius of a light is from 0 to " + MaxLightRadius + " sectors, and its intensity from -" + MaxLightIntensity + " to " + MaxLightIntensity + ".");
        }

        var copy = WadObjectEdits.CopyStatic(wadStatic);

        copy.Lights = [.. lights];
        copy.AmbientLight = (short)(ambientLight ?? wadStatic.AmbientLight);
        copy.Mesh = wadStatic.Mesh.Clone();
        StaticLighting.Apply(copy);

        bool same = copy.AmbientLight == wadStatic.AmbientLight
            && copy.Mesh.Hash == wadStatic.Mesh.Hash
            && copy.Lights.Select(ToValues).SequenceEqual(wadStatic.Lights.Select(ToValues));

        return same ? null : copy;
    }

    // The lists of the vertex data are optional, and an edit of one of them must not add the others to the wad.
    private static void AddMissingData(WadMesh mesh, VertexChange change)
    {
        int count = mesh.VertexPositions.Count;

        if (change.Shade is not null && !mesh.HasColors)
            mesh.VertexColors = [.. Enumerable.Repeat(Vector3.One, count)];

        if (change is not { Glow: null, Move: null } && !mesh.HasAttributes)
            mesh.VertexAttributes = [.. Enumerable.Repeat(new VertexAttributes(), count)];

        if (change.Weights is not null && !mesh.HasWeights)
            mesh.VertexWeights = [.. Enumerable.Range(0, count).Select(static _ => new VertexWeight())];
    }

    private static (Vector3 Position, float Radius, float Intensity) ToValues(WadLight light)
        => (light.Position, light.Radius, light.Intensity);

    private static MeshVertexWeight ToWeight(IReadOnlyList<(int Bone, float Weight)> weights, int boneCount)
    {
        const int slots = 4;
        const float tolerance = 0.01f;

        if (boneCount == 0)
            throw new ArgumentException("A static has no bones, so its vertices have no weights.");

        if (weights.Count is < 1 or > slots)
            throw new ArgumentException("A vertex is moved by 1 to " + slots + " bones, not " + weights.Count + ".");

        foreach (var (bone, _) in weights)
        {
            if (bone < 0 || bone >= boneCount)
                throw new ArgumentException("The bones are 0 to " + (boneCount - 1) + ", so there is no bone " + bone + "; object.get lists them.");
        }

        if (weights.Select(static entry => entry.Bone).Distinct().Count() != weights.Count)
            throw new ArgumentException("A bone moves a vertex once: a bone is named twice in the weights.");

        if (!weights.All(static entry => entry.Weight is > 0.0f and <= 1.0f) || MathF.Abs(weights.Sum(static entry => entry.Weight) - 1.0f) > tolerance)
            throw new ArgumentException("Each weight is above 0 and at most 1, and the weights of a vertex add up to 1.");

        var filled = weights.Concat(Enumerable.Repeat((Bone: 0, Weight: 0.0f), slots - weights.Count)).ToArray();

        return new MeshVertexWeight(
            filled[0].Bone, filled[0].Weight, filled[1].Bone, filled[1].Weight, filled[2].Bone, filled[2].Weight, filled[3].Bone, filled[3].Weight);
    }

    private static IEnumerable<int> RequireIndices(IReadOnlyList<int>? indices, int count, string what)
    {
        if (indices is null)
            return Enumerable.Range(0, count);

        if (indices.Count == 0)
            throw new ArgumentException("Name at least one " + what + ", or use all.");

        foreach (int index in indices)
        {
            if (index < 0 || index >= count)
                throw new ArgumentException("The mesh has no " + what + " " + index + "; it has " + count + ".");
        }

        return indices.Distinct();
    }
}
