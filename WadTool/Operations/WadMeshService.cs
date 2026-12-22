#nullable enable

using System;
using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Sessions;

namespace WadTool.Operations;

/// <summary>Where the texture of a face or of an animated frame comes from: a texture that an object of an open wad uses, or an image file.</summary>
/// <param name="Area">The wad of the object.</param>
/// <param name="Object">The object, or <see langword="null"/> for an image file.</param>
/// <param name="Index">The index of the texture in the texture list of the object.</param>
/// <param name="Fingerprint">The fingerprint of that list, or <see langword="null"/> to skip the check.</param>
/// <param name="Path">The image file, or <see langword="null"/> for a texture of an object.</param>
/// <param name="Pixels">The rectangle of the texture, or <see langword="null"/> for the whole texture.</param>
/// <param name="QuarterTurns">How many quarter turns the area is turned.</param>
/// <param name="Mirror">Whether the area is mirrored first.</param>
internal sealed record TextureChoice(WadArea Area, IWadObjectId? Object, int? Index, string? Fingerprint, string? Path, RectangleInt2? Pixels, int QuarterTurns = 0, bool Mirror = false);

/// <summary>
/// Changes the skeletons, the single meshes and the lights of the objects of the destination wad, and its animated texture sets, without the skeleton, mesh, static and animated texture
/// editors.
/// </summary>
/// <remarks>
/// Every change is one step of the history (<see cref="WadContentService.Commit(string, Wad2, IWadObject)"/>), with the same rules as the changes of <see cref="WadContentService"/>: a bad
/// argument throws <see cref="ArgumentException"/>, a state that does not allow the change throws <see cref="InvalidOperationException"/>, both before anything changed, and a change that would
/// change nothing records no step.
/// </remarks>
/// <param name="content">Finds the objects of the open wads and puts the changed ones into the destination.</param>
public sealed class WadMeshService(WadContentService content)
{
    /// <summary>Changes the names, the links and the offsets of bones.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="changes">The changes, one per bone.</param>
    /// <param name="fingerprint">The fingerprint of the bones, or <see langword="null"/> to skip the check.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    internal bool SetBones(IWadObjectId id, IReadOnlyList<BoneChange> changes, string? fingerprint)
        => EditSkeleton("StepSetBones", id, fingerprint, moveable => WadSkeletonEdits.WithBones(moveable, changes));

    /// <summary>Adds a bone right after another one.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="after">The bone that the new one follows.</param>
    /// <param name="values">The name, the link and the offset of the new bone.</param>
    /// <param name="meshFrom">The mesh that the new bone gets a copy of, or <see langword="null"/> for the placeholder cube of a new moveable.</param>
    /// <param name="fingerprint">The fingerprint of the bones, or <see langword="null"/> to skip the check.</param>
    internal void AddBone(IWadObjectId id, int after, BoneChange values, (WadArea Area, MeshTarget Target)? meshFrom, string? fingerprint)
    {
        var mesh = meshFrom is { } source ? GetMesh(source.Area, source.Target).Clone() : WadPlaceholderMesh.Create(values.Name ?? "Bone");

        _ = EditSkeleton("StepAddBone", id, fingerprint, moveable => WadSkeletonEdits.WithAdded(moveable, after, mesh, values));
    }

    /// <summary>Removes a bone.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="bone">The bone.</param>
    /// <param name="fingerprint">The fingerprint of the bones, or <see langword="null"/> to skip the check.</param>
    internal void RemoveBone(IWadObjectId id, int bone, string? fingerprint)
        => _ = EditSkeleton("StepRemoveBone", id, fingerprint, moveable => WadSkeletonEdits.WithRemoved(moveable, bone));

    /// <summary>Moves a bone to another place in the list of the bones.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="bone">The bone.</param>
    /// <param name="to">The index that it gets.</param>
    /// <param name="fingerprint">The fingerprint of the bones, or <see langword="null"/> to skip the check.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    internal bool MoveBone(IWadObjectId id, int bone, int to, string? fingerprint)
        => EditSkeleton("StepMoveBone", id, fingerprint, moveable => WadSkeletonEdits.WithMoved(moveable, bone, to));

    /// <summary>Gets a mesh of an object of an open wad.</summary>
    /// <param name="area">The wad.</param>
    /// <param name="target">The mesh.</param>
    /// <returns>The mesh.</returns>
    internal WadMesh GetMesh(WadArea area, MeshTarget target)
        => WadMeshEdits.GetMesh(content.RequireObject(area, target.Id), target);

    /// <summary>Writes a texture or attributes on faces of a mesh.</summary>
    /// <param name="target">The mesh.</param>
    /// <param name="faces">The faces, or <see langword="null"/> for all.</param>
    /// <param name="texture">The texture that the faces get, or <see langword="null"/> to keep theirs.</param>
    /// <param name="change">The attributes to write; its texture is ignored.</param>
    /// <param name="fingerprint">The fingerprint of the mesh, or <see langword="null"/> to skip the check.</param>
    /// <returns>The number of faces that changed.</returns>
    internal int SetFaces(MeshTarget target, IReadOnlyList<int>? faces, TextureChoice? texture, FaceChange change, string? fingerprint)
    {
        int changed = 0;

        _ = EditMesh("StepSetFaces", target, fingerprint, (wad, mesh, _) =>
        {
            var area = texture is null ? (TextureArea?)null : ResolveTexture(wad, texture);

            if (WadMeshEdits.WithFaces(mesh, faces, change with { Texture = area }, wad.GameVersion) is not { } edited)
                return null;

            changed = edited.Changed;

            return edited.Mesh;
        });

        return changed;
    }

    /// <summary>Writes shades, effects or weights on vertices of a mesh.</summary>
    /// <param name="target">The mesh.</param>
    /// <param name="vertices">The vertices, or <see langword="null"/> for all.</param>
    /// <param name="change">What to write.</param>
    /// <param name="fingerprint">The fingerprint of the mesh, or <see langword="null"/> to skip the check.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    internal bool SetVertices(MeshTarget target, IReadOnlyList<int>? vertices, VertexChange change, string? fingerprint)
        => EditMesh("StepSetVertices", target, fingerprint, (_, mesh, wadObject) => WadMeshEdits.WithVertices(mesh, vertices, change, wadObject is WadMoveable moveable ? moveable.Bones.Count : 0));

    /// <summary>Changes the hidden flag, the bounding sphere, the normals or the effects of a mesh.</summary>
    /// <param name="target">The mesh.</param>
    /// <param name="change">The changes.</param>
    /// <param name="fingerprint">The fingerprint of the mesh, or <see langword="null"/> to skip the check.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    internal bool SetProperties(MeshTarget target, MeshChange change, string? fingerprint)
        => EditMesh("StepSetMeshProperties", target, fingerprint, (_, mesh, _) => WadMeshEdits.WithProperties(mesh, change));

    /// <summary>Replaces the lights of a static and lights its vertices from them.</summary>
    /// <param name="id">The static.</param>
    /// <param name="lights">The lights.</param>
    /// <param name="ambientLight">The ambient light, or <see langword="null"/> to keep it.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    internal bool SetLights(IWadObjectId id, IReadOnlyList<WadLight> lights, int? ambientLight)
    {
        var wad = content.RequireWad(WadArea.Destination);

        if (content.RequireObject(WadArea.Destination, id) is not WadStatic wadStatic)
            throw new ArgumentException("Only a static has lights of its own.");

        return WadMeshEdits.WithLights(wadStatic, lights, ambientLight) is { } replacement && content.Commit("StepSetStaticLights", wad, replacement);
    }

    /// <summary>Changes the animated texture sets of the destination wad.</summary>
    /// <param name="step">The key of the name of the step.</param>
    /// <param name="fingerprint">The fingerprint of the sets, or <see langword="null"/> to skip the check.</param>
    /// <param name="edit">Changes the list that it gets: it adds, removes and replaces sets, and never changes one in place.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    internal bool EditAnimatedSets(string step, string? fingerprint, Action<Wad2, List<AnimatedTextureSet>> edit)
    {
        var wad = content.RequireWad(WadArea.Destination);

        WadAnimatedTextureEdits.RequireFingerprint(wad, fingerprint);

        List<AnimatedTextureSet> sets = [.. wad.AnimatedTextureSets];

        edit(wad, sets);

        return content.Commit(step, wad, sets);
    }

    /// <summary>Finds or loads a texture and cuts its area.</summary>
    /// <param name="wad">The destination wad: a texture that it has already is taken from it, so the wad keeps one instance of each image.</param>
    /// <param name="choice">The texture.</param>
    /// <returns>The texture area.</returns>
    /// <exception cref="ArgumentException">The choice is not valid, or the rectangle does not lie in the texture.</exception>
    /// <exception cref="InvalidOperationException">The textures of the object changed, or the image could not be read.</exception>
    internal TextureArea ResolveTexture(Wad2 wad, TextureChoice choice)
    {
        var texture = (choice.Object, choice.Index, choice.Path) switch
        {
            ({ } id, { } index, null) => WadContentService.RequireTexture(content.RequireObject(choice.Area, id), index, choice.Fingerprint),
            (_, null, { } path) => LoadTexture(path),
            _ => throw new ArgumentException("Name a texture by its index in textures.list, or by the path of an image file, not both.")
        };

        if (wad.MeshTexturesUnique.TryGetValue(texture, out var known))
            texture = known;

        var pixels = choice.Pixels ?? new RectangleInt2(0, 0, texture.Image.Width, texture.Image.Height);

        if (pixels.X0 < 0 || pixels.Y0 < 0 || pixels.X1 <= pixels.X0 || pixels.Y1 <= pixels.Y0 || pixels.X1 > texture.Image.Width || pixels.Y1 > texture.Image.Height)
        {
            throw new ArgumentException("The rectangle " + pixels.X0 + ", " + pixels.Y0 + " to " + pixels.X1 + ", " + pixels.Y1 + " does not lie in the texture, which is "
                + texture.Image.Width + " by " + texture.Image.Height + " pixels.");
        }

        return TextureAreas.FromRectangle(texture, new Rectangle2(pixels.X0, pixels.Y0, pixels.X1, pixels.Y1), choice.QuarterTurns, choice.Mirror, BlendMode.Normal, false);
    }

    private static WadTexture LoadTexture(string path)
    {
        var image = WadTextureFiles.Read(path, out _);

        WadTextureFiles.RequireSize(image);

        return WadTextureFiles.Create(image, null);
    }

    private bool EditSkeleton(string step, IWadObjectId id, string? fingerprint, Func<WadMoveable, WadMoveable?> edit)
    {
        var wad = content.RequireWad(WadArea.Destination);

        if (content.RequireObject(WadArea.Destination, id) is not WadMoveable moveable)
            throw new ArgumentException("Only a moveable has bones; the object is a " + (id is WadStaticId ? "static" : "sprite sequence") + ".");

        WadSkeletonEdits.RequireFingerprint(moveable, fingerprint);

        return edit(moveable) is { } replacement && content.Commit(step, wad, replacement);
    }

    private bool EditMesh(string step, MeshTarget target, string? fingerprint, Func<Wad2, WadMesh, IWadObject, WadMesh?> edit)
    {
        var wad = content.RequireWad(WadArea.Destination);
        var wadObject = content.RequireObject(WadArea.Destination, target.Id);
        var mesh = WadMeshEdits.GetMesh(wadObject, target);

        WadMeshEdits.RequireFingerprint(mesh, fingerprint);

        return edit(wad, mesh, wadObject) is { } edited && content.Commit(step, wad, WadMeshEdits.WithMesh(wadObject, target, edited));
    }
}
