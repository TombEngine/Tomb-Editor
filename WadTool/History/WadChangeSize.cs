#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.History;

/// <summary>
/// Estimates the memory that a step keeps alive that nothing else holds. A step holds the wad's own instances after the change (the wad holds them as well), so only the objects that the
/// change took out of the wad, the polygons that a conversion copied, and the texture images that only the step still references count.
/// </summary>
internal static class WadChangeSize
{
    /// <summary>The bytes that every step costs besides what it holds.</summary>
    internal const long EntryOverhead = 128;

    /// <summary>The bytes of the state of one mesh without its polygons.</summary>
    internal const long MeshStateBytes = 16;

    /// <summary>The bytes of an animated texture set, and of each of its frames.</summary>
    internal const long AnimatedSetBytes = 96;

    /// <summary>Estimates the bytes that a step that was just made keeps alive.</summary>
    /// <param name="wad">The wad, which holds the state after the change.</param>
    /// <param name="objects">The slots that changed.</param>
    /// <param name="meshes">The meshes that changed in place.</param>
    /// <param name="animatedSets">The change of the animated texture sets, or <see langword="null"/> when they did not change.</param>
    /// <param name="extensionParts">The change of what the extensions keep in the file, or <see langword="null"/> when that did not change.</param>
    /// <returns>The estimate.</returns>
    public static long Estimate(
        Wad2 wad, IReadOnlyList<ObjectChange> objects, IReadOnlyList<(MeshState Before, MeshState After)> meshes, AnimatedSetsChange? animatedSets, ExtensionPartsChange? extensionParts)
    {
        long bytes = EntryOverhead;
        var held = new HashSet<IWadObject>(GetObjects(wad), ReferenceEqualityComparer.Instance);
        var candidates = new HashSet<Texture>(ReferenceEqualityComparer.Instance);

        // An object that left the wad, or was replaced in it, is kept alive by the step alone; an instance that moved to another slot is still the wad's.
        foreach (var change in objects)
        {
            if (change.Before is null || held.Contains(change.Before))
                continue;

            bytes += WadObjectSize.Estimate(change.Before);

            foreach (var texture in GetTextures(change.Before))
                candidates.Add(texture);
        }

        foreach (var (before, after) in meshes)
        {
            bytes += MeshStateBytes;

            if (before.Polys is null)
                continue;

            bytes += before.Polys.Length * WadObjectSize.PolygonBytes;

            if (!ReferenceEquals(before.Polys, after.Polys))
                bytes += (after.Polys?.Length ?? 0) * WadObjectSize.PolygonBytes;

            AddTextures(candidates, before.Polys);
        }

        if (animatedSets is not null)
        {
            // Both lists are copies that only the step holds.
            foreach (var set in animatedSets.Before.Concat(animatedSets.After))
            {
                bytes += AnimatedSetBytes * (1 + set.Frames.Count);

                foreach (var texture in GetTextures(set))
                    candidates.Add(texture);
            }
        }

        if (extensionParts is not null)
            bytes += extensionParts.Before.GetSizeWithout(extensionParts.After);

        if (candidates.Count == 0)
            return bytes;

        // The images that the wad still uses are not the step's cost; what is left is kept alive by the step alone, each once.
        foreach (var texture in GetObjects(wad).SelectMany(GetTextures).Concat(wad.AnimatedTextureSets.SelectMany(GetTextures)))
            candidates.Remove(texture);

        return bytes + candidates.Sum(static texture => (long)texture.Image.DataSize);
    }

    private static IEnumerable<IWadObject> GetObjects(Wad2 wad)
        => wad.Moveables.Values.Cast<IWadObject>().Concat(wad.Statics.Values).Concat(wad.SpriteSequences.Values);

    private static IEnumerable<WadMesh> GetMeshes(IWadObject wadObject)
        => wadObject switch
        {
            WadMoveable moveable => moveable.Meshes.Concat(moveable.Skin is null ? [] : [moveable.Skin]).Where(static mesh => mesh is not null),
            WadStatic wadStatic when wadStatic.Mesh is not null => [wadStatic.Mesh],
            _ => []
        };

    // The images that an object references: the textures of its polygons, and the images of the sprites of a sprite sequence.
    private static IEnumerable<Texture> GetTextures(IWadObject wadObject)
    {
        if (wadObject is WadSpriteSequence sequence)
            return sequence.Sprites.Select(static sprite => (Texture)sprite.Texture).Where(static texture => texture is { IsAvailable: true });

        return GetMeshes(wadObject).SelectMany(static mesh => mesh.Polys).Select(static poly => poly.Texture.Texture).Where(static texture => texture is { IsAvailable: true });
    }

    private static IEnumerable<Texture> GetTextures(AnimatedTextureSet set)
        => set.Frames.Select(static frame => frame.Texture).OfType<Texture>().Where(static texture => texture.IsAvailable);

    private static void AddTextures(HashSet<Texture> textures, IEnumerable<WadPolygon> polygons)
    {
        foreach (var poly in polygons)
        {
            if (poly.Texture.Texture is { IsAvailable: true } texture)
                textures.Add(texture);
        }
    }
}
