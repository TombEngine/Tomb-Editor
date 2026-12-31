#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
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
    // What each picture of the edit becomes, as the hashes of both. One can become what another one was, so the wad is changed only when all are known.
    private readonly Dictionary<Hash, Hash> _changedPictures = [];

    // The texture of each new picture. The last change decides when several get the same one.
    private readonly Dictionary<Hash, WadTexture> _newPictures = [];

    // Each picture before the changes, with the far corner of what the faces and frames show of it. It is found once, because that goes through all faces of the wad.
    private Dictionary<Hash, (WadTexture Texture, Vector2 End)>? _oldPictures;

    private void Change(int index, SetPictureFile change)
    {
        Hash hash = new WadTexture(WadMeshWriter.CreateImage(change.Picture)).Hash;

        if (_changedPictures.ContainsKey(hash))
            throw Refuse(index, "PictureTwice");

        _oldPictures ??= FindOldPictures();

        if (!_oldPictures.TryGetValue(hash, out (WadTexture Texture, Vector2 End) old))
            throw Refuse(index, "NoPicture");

        WadTexture texture = change.File is { } file ? ReadPictureFile(index, file) : Embed(old.Texture);

        if (texture.Hash != hash && (old.End.X > texture.Image.Width || old.End.Y > texture.Image.Height))
            throw Refuse(index, "PictureSize", change.File!);

        _changedPictures.Add(hash, texture.Hash);
        _newPictures[texture.Hash] = texture;
    }

    // A texture that no change names, but that shows a new picture, comes from the file of that one too.
    private void ReplacePictures()
    {
        Dictionary<Texture, WadTexture> replaced = new(ReferenceEqualityComparer.Instance);

        foreach (WadTexture known in GetTextures().Distinct<WadTexture>(ReferenceEqualityComparer.Instance))
        {
            // A picture that comes from the file already is no change.
            if (_newPictures.TryGetValue(_changedPictures.GetValueOrDefault(known.Hash, known.Hash), out WadTexture? texture) && (known.Hash != texture.Hash || known.FilePath != texture.FilePath))
                replaced.Add(known, texture);
        }

        if (replaced.Count > 0)
            ReplaceTextures(replaced);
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

    private Dictionary<Hash, (WadTexture Texture, Vector2 End)> FindOldPictures()
    {
        Dictionary<Hash, (WadTexture Texture, Vector2 End)> pictures = [];

        foreach (WadTexture texture in _next.MeshTexturesUnique)
            pictures.TryAdd(texture.Hash, (texture, Vector2.Zero));

        foreach (WadPolygon polygon in _next.MeshesUnique.OfType<WadMesh>().SelectMany(static mesh => mesh.Polys))
            Reach(polygon.Texture.Texture, polygon.Texture.GetCanonicalTexture(polygon.IsTriangle).TexCoords);

        foreach (AnimatedTextureFrame frame in _next.AnimatedTextureSets.SelectMany(static set => set.Frames))
            Reach(frame.Texture, [frame.TexCoord0, frame.TexCoord1, frame.TexCoord2, frame.TexCoord3]);

        return pictures;

        void Reach(Texture? texture, Vector2[] corners)
        {
            if (texture is WadTexture known && pictures.TryGetValue(known.Hash, out (WadTexture Texture, Vector2 End) picture))
                pictures[known.Hash] = (picture.Texture, corners.Aggregate(picture.End, Vector2.Max));
        }
    }

    private IEnumerable<WadTexture> GetTextures()
        => _next.MeshesUnique.OfType<WadMesh>().SelectMany(static mesh => mesh.Polys).Select(static polygon => polygon.Texture.Texture)
            .Concat(_next.AnimatedTextureSets.SelectMany(static set => set.Frames).Select(static frame => frame.Texture)).OfType<WadTexture>();

    private void ReplaceTextures(Dictionary<Texture, WadTexture> replaced)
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
            frame.Texture = replaced[frame.Texture];

        bool Shows(WadMesh? mesh)
            => mesh is not null && mesh.Polys.Exists(polygon => Find(polygon.Texture.Texture) is not null);

        bool ShowsFrame(AnimatedTextureFrame frame)
            => Find(frame.Texture) is not null;

        WadTexture? Find(Texture? texture)
            => texture is null ? null : replaced.GetValueOrDefault(texture);

        WadMesh GetEdited(WadMesh mesh)
        {
            if (meshes.TryGetValue(mesh, out WadMesh? edited))
                return edited;

            edited = mesh.Clone();
            meshes.Add(mesh, edited);

            for (int i = 0; i < edited.Polys.Count; i++)
            {
                WadPolygon polygon = edited.Polys[i];

                if (Find(polygon.Texture.Texture) is { } texture)
                {
                    polygon.Texture.Texture = texture;
                    edited.Polys[i] = polygon;
                }
            }

            return edited;
        }
    }
}
