#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.MeshEditing;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

// The files that the pictures of the wad come from. Every face and every frame that shows a picture gets the same new texture, because the file of the wad keeps each picture once.
internal sealed partial class WadEditPlan
{
    private readonly HashSet<Hash> _changedPictures = [];

    private void Change(int index, SetPictureFile change)
    {
        Hash hash = new WadTexture(WadMeshWriter.CreateImage(change.Picture)).Hash;

        if (!_changedPictures.Add(hash))
            throw Refuse(index, "PictureTwice");

        if (_next.MeshTexturesUnique.FirstOrDefault(texture => texture.Hash == hash) is not { } old)
            throw Refuse(index, "NoPicture");

        WadTexture texture = change.File is { } file ? ReadPictureFile(index, file) : Embed(old);
        WadTexture[] replaced = [.. GetTextures().Where(known => known.Hash == hash || known.Hash == texture.Hash).Distinct<WadTexture>(ReferenceEqualityComparer.Instance)];

        // A picture that comes from the file already is no change.
        if (replaced.All(known => known.Hash == texture.Hash && known.FilePath == texture.FilePath))
            return;

        if (texture.Hash != hash && replaced.Any(known => known.Hash == hash && !Fits(known, texture.Image)))
            throw Refuse(index, "PictureSize", change.File!);

        ReplaceTextures([.. replaced], texture);
    }

    private static WadTexture Embed(WadTexture texture)
    {
        ImageC image = texture.Image;

        image.FileName = null;

        return new WadTexture(image);
    }

    // The picture is as after the next load of the wad.
    private WadTexture ReadPictureFile(int index, string file)
    {
        // A path that is not whole would depend on the folder that WadTool was started in.
        if (!Path.IsPathFullyQualified(file))
            throw Refuse(index, "NoPictureFile", file);

        ImageC image;

        try
        {
            image = ImageC.FromFile(Path.GetFullPath(file));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw Refuse(index, "NoPictureFile", file);
        }

        if (image.Width > MeshTextures.MaxPictureSize || image.Height > MeshTextures.MaxPictureSize)
            throw Refuse(index, "PictureSize", file);

        image.ReplaceColor(new ColorC(255, 0, 255, 255), new ColorC(0, 0, 0, 0));

        return new WadTexture(image) { AbsolutePath = image.FileName };
    }

    private bool Fits(WadTexture texture, ImageC image)
        => MeshTextures.CheckReplacement(_next, texture, image.Width, image.Height) != TextureReplacementCheck.TooSmall
            && _next.AnimatedTextureSets.SelectMany(static set => set.Frames).Where(frame => ReferenceEquals(frame.Texture, texture))
                .All(frame => frame.Area is var area && area.End.X <= image.Width && area.End.Y <= image.Height);

    private IEnumerable<WadTexture> GetTextures()
        => _next.MeshesUnique.OfType<WadMesh>().SelectMany(static mesh => mesh.Polys).Select(static polygon => polygon.Texture.Texture)
            .Concat(_next.AnimatedTextureSets.SelectMany(static set => set.Frames).Select(static frame => frame.Texture)).OfType<WadTexture>();

    private void ReplaceTextures(HashSet<Texture> old, WadTexture texture)
    {
        // Objects that share a mesh share the new one too.
        Dictionary<WadMesh, WadMesh> meshes = new(ReferenceEqualityComparer.Instance);

        foreach (WadMoveable moveable in _next.Moveables.Values.Where(moveable => moveable.Meshes.Exists(Shows) || Shows(moveable.Skin)).ToArray())
        {
            WadMoveable edited = WadObjectEdits.CopyMoveable(moveable);

            for (int i = 0; i < edited.Bones.Count; i++)
            {
                if (!Shows(edited.Bones[i].Mesh))
                    continue;

                edited.Bones[i] = WadObjectEdits.CopyBone(edited.Bones[i]);
                edited.Bones[i].Mesh = GetEdited(edited.Bones[i].Mesh);
            }

            if (edited.Skin is not null && Shows(edited.Skin))
                edited.Skin = GetEdited(edited.Skin);

            WadObjectEdits.Replace(_next, edited);
        }

        foreach (WadStatic wadStatic in _next.Statics.Values.Where(wadStatic => Shows(wadStatic.Mesh)).ToArray())
        {
            WadStatic edited = WadObjectEdits.CopyStatic(wadStatic);

            edited.Mesh = GetEdited(edited.Mesh);
            WadObjectEdits.Replace(_next, edited);
        }

        if (!_next.AnimatedTextureSets.Exists(set => set.Frames.Exists(ShowsFrame)))
            return;

        _next.AnimatedTextureSets = _next.AnimatedTextureSets.ConvertAll(static set => set.Clone());
        _animatedTexturesAreSet = true;

        foreach (AnimatedTextureFrame frame in _next.AnimatedTextureSets.SelectMany(static set => set.Frames).Where(ShowsFrame))
            frame.Texture = texture;

        bool Shows(WadMesh? mesh)
            => mesh is not null && mesh.Polys.Exists(polygon => old.Contains(polygon.Texture.Texture));

        bool ShowsFrame(AnimatedTextureFrame frame)
            => frame.Texture is not null && old.Contains(frame.Texture);

        WadMesh GetEdited(WadMesh mesh)
        {
            if (meshes.TryGetValue(mesh, out WadMesh? edited))
                return edited;

            edited = mesh.Clone();
            meshes.Add(mesh, edited);

            for (int i = 0; i < edited.Polys.Count; i++)
            {
                WadPolygon polygon = edited.Polys[i];

                if (old.Contains(polygon.Texture.Texture))
                {
                    polygon.Texture.Texture = texture;
                    edited.Polys[i] = polygon;
                }
            }

            return edited;
        }
    }
}
