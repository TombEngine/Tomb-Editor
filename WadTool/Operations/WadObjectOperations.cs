#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData.Engines;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>
/// The changes that WadTool makes to the objects of a wad, without a window, a dialog or a message: the cores of the operations of the main window, which ask and report
/// around them.
/// </summary>
/// <remarks>The operations change the wad that they get and report what they did. Telling the document state of the wad about the change (its messages) is the job of the caller.</remarks>
internal static class WadObjectOperations
{
    /// <summary>The size of the texture pages that the consolidation packs the meshes into.</summary>
    public const int ConsolidateTexturePageSize = 2048;

    /// <summary>Sets the lighting type of the meshes of the objects.</summary>
    /// <param name="wad">The wad that holds the objects.</param>
    /// <param name="ids">The objects; an id that is not in the wad is skipped.</param>
    /// <param name="type">The lighting type.</param>
    /// <returns>The number of meshes that had another type.</returns>
    public static int ConvertLighting(Wad2 wad, IEnumerable<IWadObjectId> ids, WadMeshLightingType type)
    {
        int counter = 0;

        foreach (var id in ids)
        {
            var obj = wad.TryGet(id);

            if (obj is null)
                continue;

            if (obj is WadMoveable moveable)
            {
                foreach (var mesh in moveable.Meshes)
                {
                    if (mesh.LightingType != type)
                    {
                        mesh.LightingType = type;
                        counter++;
                    }
                }
            }
            else if (obj is WadStatic @static)
            {
                var mesh = @static.Mesh;

                if (mesh.LightingType != type)
                {
                    mesh.LightingType = type;
                    counter++;
                }
            }
        }

        return counter;
    }

    /// <summary>Changes the texture mapping mode of the meshes of the objects.</summary>
    /// <param name="wad">The wad that holds the objects.</param>
    /// <param name="ids">The objects; an id that is not in the wad is skipped.</param>
    /// <param name="uvMapped"><see langword="true"/> for UV-mapped textures, <see langword="false"/> for tiled textures.</param>
    /// <returns>The number of meshes that were converted.</returns>
    public static int ConvertUvMapping(Wad2 wad, IEnumerable<IWadObjectId> ids, bool uvMapped)
    {
        int counter = 0;

        void Convert(WadMesh mesh)
        {
            if (mesh.Polys.Count == 0)
                return;

            var area = new Rectangle2(0, 0, mesh.Polys[0].Texture.Texture.Image.Width, mesh.Polys[0].Texture.Texture.Image.Height);

            // Faces that show the whole picture as a page already are left alone.
            if (uvMapped && mesh.Polys.All(poly => poly.Texture.ParentArea == area))
                return;

            for (int i = 0; i < mesh.Polys.Count; i++)
            {
                var poly = mesh.Polys[i];

                if (uvMapped)
                    poly.Texture.SetParentArea(EngineSpec.OfOrUnknown(wad.GameVersion).Wads.UvMappedPageSize);
                else
                    poly.Texture.ClearParentArea();

                mesh.Polys[i] = poly;
            }

            counter++;
        }

        foreach (var id in ids)
        {
            var obj = wad.TryGet(id);

            if (obj is WadMoveable moveable)
                moveable.Meshes.ForEach(Convert);
            else if (obj is WadStatic @static)
                Convert(@static.Mesh);
        }

        return counter;
    }

    /// <summary>Packs the textures of the meshes of the objects into shared texture pages.</summary>
    /// <param name="wad">The wad that holds the objects.</param>
    /// <param name="ids">The objects; an id that is not in the wad is skipped.</param>
    /// <param name="objectCount">The number of objects that had meshes.</param>
    /// <returns><see langword="true"/> when something could be packed.</returns>
    public static bool ConsolidateTextures(Wad2 wad, IEnumerable<IWadObjectId> ids, out int objectCount)
    {
        var meshes = GatherObjectMeshes(wad, ids, out objectCount);

        return WadMesh.ConsolidateTextures(meshes, 0, ConsolidateTexturePageSize);
    }

    /// <summary>
    /// Gathers the distinct meshes of the given objects so their textures can be consolidated in a single pass: all of them share one set of texture pages and a texture used
    /// by more than one object is packed only once instead of being duplicated per object.
    /// </summary>
    /// <param name="wad">The wad that holds the objects.</param>
    /// <param name="objectIds">The objects; an id that is not in the wad is skipped.</param>
    /// <param name="objectCount">The number of objects that had meshes.</param>
    /// <returns>The meshes, each once.</returns>
    public static List<WadMesh> GatherObjectMeshes(Wad2? wad, IEnumerable<IWadObjectId> objectIds, out int objectCount)
    {
        var meshes = new List<WadMesh>();
        objectCount = 0;

        foreach (var id in objectIds)
        {
            var obj = wad?.TryGet(id);

            if (obj is null)
                continue;

            if (obj is WadMoveable moveable)
            {
                var moveableMeshes = moveable.Meshes.Where(mesh => mesh is not null).ToList();

                if (moveableMeshes.Count > 0)
                {
                    meshes.AddRange(moveableMeshes);
                    objectCount++;
                }
            }
            else if (obj is WadStatic @static && @static.Mesh is not null)
            {
                meshes.Add(@static.Mesh);
                objectCount++;
            }
        }

        // De-duplicate shared mesh instances so a mesh referenced by multiple objects is packed once.
        return meshes.Distinct().ToList();
    }

    /// <summary>Checks that every id names an object of the wad.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="ids">The ids to check; the same id twice counts once.</param>
    /// <returns>The distinct ids, in the order that they came.</returns>
    /// <exception cref="ArgumentException">An id names no object of the wad. Nothing has changed then, so a caller that checks first changes nothing on a bad id.</exception>
    public static IReadOnlyList<IWadObjectId> RequireObjects(Wad2 wad, IEnumerable<IWadObjectId> ids)
    {
        var distinct = ids.Distinct().ToList();

        foreach (var id in distinct)
        {
            if (wad.TryGet(id) is null)
                throw new ArgumentException("The wad has no object in the slot " + id.ToString(wad.GameVersion) + ".");
        }

        return distinct;
    }

    /// <summary>Removes the objects from the wad.</summary>
    /// <param name="wad">The wad that holds the objects.</param>
    /// <param name="ids">The objects to remove.</param>
    public static void RemoveObjects(Wad2 wad, IEnumerable<IWadObjectId> ids)
    {
        foreach (var id in ids)
            wad.Remove(id);
    }

    /// <summary>Moves an object to another slot.</summary>
    /// <param name="wad">The wad that holds the object.</param>
    /// <param name="oldId">The slot of the object.</param>
    /// <param name="newId">The slot to move it to.</param>
    /// <exception cref="ArgumentException">The object is not in the wad, the new slot is of another kind (Wad2 would remove the object and then fail to add it), or the new slot is occupied. Nothing has changed then.</exception>
    public static void AssignId(Wad2 wad, IWadObjectId oldId, IWadObjectId newId)
    {
        if (wad.TryGet(oldId) is null)
            throw new ArgumentException("The wad has no object in the slot " + oldId.ToString(wad.GameVersion) + ".");

        if (oldId.GetType() != newId.GetType())
            throw new ArgumentException("An object cannot move to a slot of another kind: " + oldId.ToString(wad.GameVersion) + " to " + newId.ToString(wad.GameVersion) + ".");

        if (wad.Contains(newId))
            throw new ArgumentException("The slot " + newId.ToString(wad.GameVersion) + " is already occupied.");

        wad.AssignNewId(oldId, newId);
    }
}
