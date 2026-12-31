#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;

namespace TombLib.Wad.MeshEditing;

/// <summary>What replacing a texture of a wad with a picture of another size would do.</summary>
public enum TextureReplacementCheck
{
    /// <summary>No face of the wad uses the texture.</summary>
    Unused,

    /// <summary>Faces of the wad use the texture, and every texture area of them fits in the new picture.</summary>
    Used,

    /// <summary>A texture area that uses the texture reaches past the new picture.</summary>
    TooSmall
}

/// <summary>The textures of the meshes of a wad as the mesh editor lists, finds and replaces them.</summary>
public static class MeshTextures
{
    /// <summary>The largest width and height of a picture that a mesh can get. The places of the faces in a larger one would not be exact.</summary>
    public const int MaxPictureSize = 2048;

    /// <summary>
    /// Lists the textures that the mesh editor offers, each once and in this order: the textures that the user loaded, those of the faces of the mesh, then, for the whole wad,
    /// those of the faces of every mesh of the wad and of the frames of its animated texture sets. Textures that are not loaded, and frames without a texture, are left
    /// out; the textures that the user loaded are always listed.
    /// </summary>
    /// <param name="userTextures">The textures that the user loaded in the editor.</param>
    /// <param name="mesh">The mesh, or <see langword="null"/> when there is no mesh with vertices.</param>
    /// <param name="wad">The wad whose textures are listed too, or <see langword="null"/> to list only those of the mesh.</param>
    /// <returns>The textures.</returns>
    public static List<Texture> Collect(IEnumerable<Texture> userTextures, WadMesh? mesh, Wad2? wad)
    {
        var list = new List<Texture>(userTextures);

        if (mesh is not null)
            AddFaceTextures(list, mesh);

        if (wad is null)
            return list;

        foreach (var wadMesh in wad.MeshesUnique)
            AddFaceTextures(list, wadMesh);

        foreach (var set in wad.AnimatedTextureSets)
        {
            foreach (var frame in set.Frames)
            {
                if (frame.Texture is { IsAvailable: true } texture && !list.Contains(texture))
                    list.Add(texture);
            }
        }

        return list;
    }

    /// <summary>Tells whether the faces of a mesh use exactly the textures that the meshes and animated textures of the wad use.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="wad">The wad.</param>
    /// <returns><see langword="true"/> when both use the same textures.</returns>
    public static bool UsesTheTexturesOfTheWad(WadMesh mesh, Wad2 wad)
        => wad.MeshTexturesUnique.SetEquals(mesh.TextureAreas.Select(area => area.Texture as WadTexture));

    /// <summary>Finds the next mesh, after the one at <paramref name="start"/> and wrapping around, that has a face with a texture area of <paramref name="texture"/> that overlaps <paramref name="area"/>.</summary>
    /// <param name="meshes">The meshes in the order of the search; an entry may be <see langword="null"/>, which is skipped.</param>
    /// <param name="start">The index of the first mesh that is searched.</param>
    /// <param name="texture">The texture.</param>
    /// <param name="area">The area of the texture, in pixels.</param>
    /// <returns>The index of the mesh and of its first such face, or <see langword="null"/> when no mesh has one.</returns>
    public static (int Mesh, int Face)? FindFace(IReadOnlyList<WadMesh?> meshes, int start, Texture? texture, Rectangle2 area)
    {
        for (int offset = 0; offset < meshes.Count; offset++)
        {
            int index = (start + offset) % meshes.Count;

            if (meshes[index] is not { } mesh)
                continue;

            int face = mesh.Polys.IndexOf(poly => poly.Texture.Texture == texture && poly.Texture.GetRect().Intersects(area));

            if (face >= 0)
                return (index, face);
        }

        return null;
    }

    /// <summary>Checks a replacement of a texture of a wad with a picture of another size.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="texture">The texture that would be replaced.</param>
    /// <param name="width">The width of the new picture, in pixels.</param>
    /// <param name="height">The height of the new picture, in pixels.</param>
    /// <returns>Whether faces use the texture and whether the new picture is large enough for them.</returns>
    public static TextureReplacementCheck CheckReplacement(Wad2 wad, Texture texture, int width, int height)
    {
        bool used = false;

        foreach (var area in wad.MeshTexInfosUnique)
        {
            if (area.Texture != texture)
                continue;

            used = true;

            if (area.TexCoords.Any(corner => corner.X > width || corner.Y > height))
                return TextureReplacementCheck.TooSmall;
        }

        return used ? TextureReplacementCheck.Used : TextureReplacementCheck.Unused;
    }

    /// <summary>Makes every face of a mesh that uses one texture use another, with the same texture area.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="texture">The texture that is replaced.</param>
    /// <param name="replacement">The texture that replaces it.</param>
    public static void Replace(WadMesh mesh, Texture texture, Texture replacement)
        => Replace([(mesh, FindFaces(mesh, texture))], replacement);

    /// <summary>Finds the faces of the meshes of a wad (the meshes and skins of the moveables and the meshes of the statics) that use a texture.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="texture">The texture.</param>
    /// <returns>Each mesh with such faces once, with the indices of the faces.</returns>
    public static IReadOnlyList<(WadMesh Mesh, int[] Faces)> FindUses(Wad2 wad, Texture texture)
    {
        var meshes = wad.Moveables.Values.SelectMany(static moveable => moveable.Skin is null ? moveable.Meshes : moveable.Meshes.Append(moveable.Skin))
            .Concat(wad.Statics.Values.Select(static staticMesh => staticMesh.Mesh))
            .Distinct();

        return [.. meshes.Select(mesh => (mesh, FindFaces(mesh, texture))).Where(static use => use.Item2.Length > 0)];
    }

    /// <summary>Gives faces another texture, with the same texture area.</summary>
    /// <param name="uses">The meshes with the indices of the faces, as <see cref="FindUses"/> gives them.</param>
    /// <param name="replacement">The texture.</param>
    public static void Replace(IEnumerable<(WadMesh Mesh, int[] Faces)> uses, Texture replacement)
    {
        foreach (var (mesh, faces) in uses)
        {
            foreach (int index in faces)
            {
                var face = mesh.Polys[index];
                face.Texture.Texture = replacement;
                mesh.Polys[index] = face;
            }
        }
    }

    private static int[] FindFaces(WadMesh mesh, Texture texture)
        => [.. Enumerable.Range(0, mesh.Polys.Count).Where(index => mesh.Polys[index].Texture.Texture == texture)];

    private static void AddFaceTextures(List<Texture> list, WadMesh mesh)
    {
        foreach (var poly in mesh.Polys)
        {
            if (poly.Texture.Texture.IsAvailable && !list.Contains(poly.Texture.Texture))
                list.Add(poly.Texture.Texture);
        }
    }
}
