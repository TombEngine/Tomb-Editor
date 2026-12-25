#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using TombLib;
using TombLib.LevelData;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace WadTool.Operations;

/// <summary>The properties of a static that a command changes; a <see langword="null"/> member keeps the value.</summary>
/// <param name="VisibilityBox">The visibility box, whose minimum holds the top as the static editor makes it.</param>
/// <param name="CollisionBox">The collision box, in the same order.</param>
/// <param name="FitVisibilityBoxToMesh">Whether the visibility box becomes the bounds of the mesh.</param>
/// <param name="FitCollisionBoxToMesh">Whether the collision box becomes the bounds of the mesh.</param>
/// <param name="AmbientLight">The ambient light, from 0 to 255.</param>
/// <param name="Shatter">Whether the static shatters.</param>
/// <param name="ShatterSoundId">The sound of the shatter, or -1 for the default.</param>
public sealed record StaticChanges(
    BoundingBox? VisibilityBox,
    BoundingBox? CollisionBox,
    bool FitVisibilityBoxToMesh,
    bool FitCollisionBoxToMesh,
    int? AmbientLight,
    bool? Shatter,
    int? ShatterSoundId);

/// <summary>
/// The changes of single objects that the commands make without an editor: new instances that replace an object in its slot (so the undo history, which compares the instances of the slots,
/// records them), the Lua properties, the properties of a static, the meshes and the textures.
/// </summary>
/// <remarks>
/// An edit never changes the instance that is in the wad: it changes a copy and puts the copy into the slot, as the skeleton editor does. The copy shares what the edit does not touch (the
/// meshes, the bones and the animations that stay), so it costs little, and the old instance, which the undo step keeps, stays as it was.
/// </remarks>
internal static class WadObjectEdits
{
    /// <summary>The largest side of a texture image, as the mesh editor allows.</summary>
    public const int MaxTextureSize = 2048;

    /// <summary>Makes a new instance of a moveable that shares the bones, the meshes and the animations of the original, with lists of its own.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <returns>The copy, with the same id.</returns>
    public static WadMoveable CopyMoveable(WadMoveable moveable)
    {
        var copy = new WadMoveable(moveable.Id)
        {
            Skin = moveable.Skin,
            LuaProperties = moveable.LuaProperties.Clone(),
            ScaleNote = moveable.ScaleNote
        };

        copy.Bones.AddRange(moveable.Bones);
        copy.Animations.AddRange(moveable.Animations);

        return copy;
    }

    /// <summary>Makes a new instance of a static that shares the mesh of the original, with its own lights list and Lua properties.</summary>
    /// <param name="wadStatic">The static.</param>
    /// <returns>The copy, with the same id.</returns>
    public static WadStatic CopyStatic(WadStatic wadStatic)
    {
        // Built field by field: WadStatic.Clone would deep-clone the mesh only to drop it.
        return new WadStatic(wadStatic.Id)
        {
            Mesh = wadStatic.Mesh,
            Flags = wadStatic.Flags,
            VisibilityBox = wadStatic.VisibilityBox,
            CollisionBox = wadStatic.CollisionBox,
            Lights = [.. wadStatic.Lights],
            AmbientLight = wadStatic.AmbientLight,
            Shatter = wadStatic.Shatter,
            ShatterSoundID = wadStatic.ShatterSoundID,
            LuaProperties = wadStatic.LuaProperties.Clone(),
            ScaleNote = wadStatic.ScaleNote
        };
    }

    /// <summary>Makes a new instance of a bone that shares the mesh of the original.</summary>
    /// <param name="bone">The bone.</param>
    /// <returns>The copy.</returns>
    public static WadBone CopyBone(WadBone bone)
    {
        // WadBone.Clone would copy the mesh too.
        var copy = new WadBone
        {
            Name = bone.Name,
            Mesh = bone.Mesh,
            Translation = bone.Translation,
            AbsoluteTranslation = bone.AbsoluteTranslation,
            Parent = bone.Parent,
            OpCode = bone.OpCode
        };

        copy.Children.AddRange(bone.Children);

        return copy;
    }

    /// <summary>Puts a new instance into the slot of an object.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="wadObject">The new instance, whose id names the slot.</param>
    public static void Replace(Wad2 wad, IWadObject wadObject)
    {
        // The instance goes into the slot as it is: Wad2.Add would store a copy.
        switch (wadObject)
        {
            case WadMoveable moveable:
                wad.Moveables[moveable.Id] = moveable;
                break;

            case WadStatic wadStatic:
                wad.Statics[wadStatic.Id] = wadStatic;
                break;

            case WadSpriteSequence sequence:
                wad.SpriteSequences[sequence.Id] = sequence;
                break;

            default:
                throw new ArgumentException("The object is of a kind that a wad has no slots for.", nameof(wadObject));
        }
    }

    /// <summary>Makes the object that a new slot of the window starts with.</summary>
    /// <param name="id">The slot.</param>
    /// <returns>A moveable with one bone and a placeholder mesh, a static with an empty mesh, or an empty sprite sequence.</returns>
    public static IWadObject CreateEmpty(IWadObjectId id)
    {
        switch (id)
        {
            case WadMoveableId moveableId:
                var moveable = new WadMoveable(moveableId);
                moveable.Bones.Add(new WadBone { Name = "Root", Mesh = WadPlaceholderMesh.Create("Root") });
                return moveable;

            case WadStaticId staticId:
                // A mesh of its own: the default is the shared WadMesh.Empty, which an edit in place would change for every static.
                return new WadStatic(staticId) { Mesh = WadMesh.Empty.Clone() };

            case WadSpriteSequenceId sequenceId:
                return new WadSpriteSequence(sequenceId);

            default:
                throw new ArgumentException("The id is of a kind that a wad has no slots for.", nameof(id));
        }
    }

    /// <summary>Gets the Lua property definitions that the catalogs have for an object.</summary>
    /// <param name="wad">The wad, whose game version picks the catalog.</param>
    /// <param name="id">The object.</param>
    /// <returns>The definitions; empty for a sprite sequence, or when the catalog has none.</returns>
    public static IReadOnlyList<LuaPropertyDefinition> GetLuaDefinitions(Wad2 wad, IWadObjectId id)
        => id switch
        {
            WadMoveableId moveable => LuaPropertyCatalog.GetDefinitions(ObjectKind.Moveable, moveable.TypeId, wad.GameVersion),
            WadStaticId wadStatic => LuaPropertyCatalog.GetDefinitions(ObjectKind.Static, wadStatic.TypeId, wad.GameVersion),
            _ => []
        };

    /// <summary>Gets the Lua properties of an object.</summary>
    /// <param name="wadObject">The object.</param>
    /// <returns>The container, or <see langword="null"/> for a sprite sequence.</returns>
    public static LuaPropertyContainer? GetLuaProperties(IWadObject wadObject)
        => wadObject switch
        {
            WadMoveable moveable => moveable.LuaProperties,
            WadStatic wadStatic => wadStatic.LuaProperties,
            _ => null
        };

    /// <summary>Makes a copy of an object with other Lua property values.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="wadObject">The moveable or the static.</param>
    /// <param name="values">The values by internal name; a <see langword="null"/> value removes the value.</param>
    /// <param name="clearOthers">Whether the values that are not named are removed.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing would change.</returns>
    /// <exception cref="ArgumentException">The object has no Lua properties, a name is not in the catalog for the object, or a value does not fit its type.</exception>
    public static IWadObject? WithLuaProperties(Wad2 wad, IWadObject wadObject, IReadOnlyList<KeyValuePair<string, string?>> values, bool clearOthers)
    {
        var current = GetLuaProperties(wadObject) ?? throw new ArgumentException("A sprite sequence has no Lua properties.");
        var definitions = GetLuaDefinitions(wad, wadObject.Id);
        var properties = clearOthers ? new LuaPropertyContainer() : current.Clone();

        foreach (var (name, value) in values)
        {
            var definition = definitions.FirstOrDefault(entry => string.Equals(entry.InternalName, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException("The catalogs define no Lua property \"" + name + "\" for " + wadObject.Id.ToString(wad.GameVersion) + "." + DescribeNames(definitions));

            if (value is not null && !LuaValueParser.ValidateBoxedValue(definition.Type, value))
                throw new ArgumentException("The value " + value + " does not fit the Lua property \"" + definition.InternalName + "\", which is of the type " + definition.Type + ".");

            properties.SetValue(definition.InternalName, value);
        }

        if (SameProperties(current, properties))
            return null;

        switch (wadObject)
        {
            case WadMoveable moveable:
                var moveableCopy = CopyMoveable(moveable);
                moveableCopy.LuaProperties = properties;
                return moveableCopy;

            case WadStatic wadStatic:
                var staticCopy = CopyStatic(wadStatic);
                staticCopy.LuaProperties = properties;
                return staticCopy;

            default:
                throw new ArgumentException("A sprite sequence has no Lua properties.");
        }
    }

    /// <summary>Makes a copy of a static with other properties.</summary>
    /// <param name="wadStatic">The static.</param>
    /// <param name="changes">The changes.</param>
    /// <returns>The copy, or <see langword="null"/> when nothing would change.</returns>
    /// <exception cref="ArgumentException">A value is out of its range, a box is inverted, or a box is given and fitted at once.</exception>
    public static WadStatic? WithProperties(WadStatic wadStatic, StaticChanges changes)
    {
        if (changes.VisibilityBox is not null && changes.FitVisibilityBoxToMesh)
            throw new ArgumentException("Give the visibility box or fit it to the mesh, not both.");

        if (changes.CollisionBox is not null && changes.FitCollisionBoxToMesh)
            throw new ArgumentException("Give the collision box or fit it to the mesh, not both.");

        RequireOrdered(changes.VisibilityBox, wadStatic.VisibilityBox, "visibility box");
        RequireOrdered(changes.CollisionBox, wadStatic.CollisionBox, "collision box");

        if (changes.AmbientLight is { } ambient && ambient is < 0 or > 255)
            throw new ArgumentException("The ambient light is from 0 to 255, not " + ambient + ".");

        if (changes.ShatterSoundId is { } sound && sound < -1)
            throw new ArgumentException("The sound of the shatter is a sound id or -1 for the default, not " + sound + ".");

        if ((changes.FitVisibilityBoxToMesh || changes.FitCollisionBoxToMesh) && wadStatic.Mesh.VertexPositions.Count == 0)
            throw new ArgumentException("The mesh of the static has no vertices, so a box cannot fit it.");

        var meshBounds = BoxAround(wadStatic.Mesh);
        var copy = CopyStatic(wadStatic);

        copy.VisibilityBox = changes.FitVisibilityBoxToMesh ? meshBounds : changes.VisibilityBox ?? copy.VisibilityBox;
        copy.CollisionBox = changes.FitCollisionBoxToMesh ? meshBounds : changes.CollisionBox ?? copy.CollisionBox;
        copy.AmbientLight = changes.AmbientLight is { } light ? (short)light : copy.AmbientLight;
        copy.Shatter = changes.Shatter ?? copy.Shatter;
        copy.ShatterSoundID = changes.ShatterSoundId ?? copy.ShatterSoundID;

        bool same = copy.VisibilityBox == wadStatic.VisibilityBox
            && copy.CollisionBox == wadStatic.CollisionBox
            && copy.AmbientLight == wadStatic.AmbientLight
            && copy.Shatter == wadStatic.Shatter
            && copy.ShatterSoundID == wadStatic.ShatterSoundID;

        return same ? null : copy;
    }

    /// <summary>Gets the box of a static that lies around its mesh, as the static editor calculates it: its minimum holds the top.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <returns>The box.</returns>
    public static BoundingBox BoxAround(WadMesh mesh)
        => mesh.CalculateBoundingBox(Matrix4x4.Identity);

    /// <summary>Makes a copy of an object with another mesh: the mesh of a static, which then has its original size, or the mesh of a bone of a moveable.</summary>
    /// <param name="wadObject">The moveable or the static.</param>
    /// <param name="bone">The bone of a moveable, or <see langword="null"/> for a static.</param>
    /// <param name="mesh">The new mesh, which the copy owns.</param>
    /// <param name="fitBoxes">Whether the boxes of a static become the bounds of the new mesh.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">The object is a sprite sequence, a bone is missing for a moveable, given for a static, or out of range.</exception>
    public static IWadObject WithMesh(IWadObject wadObject, int? bone, WadMesh mesh, bool fitBoxes)
    {
        switch (wadObject)
        {
            case WadStatic wadStatic:
                if (bone is not null)
                    throw new ArgumentException("A static has one mesh and no bones: leave out the bone.");

                var staticCopy = CopyStatic(wadStatic);
                staticCopy.Mesh = mesh;
                staticCopy.ScaleNote = null;

                if (fitBoxes)
                {
                    var bounds = BoxAround(mesh);
                    staticCopy.VisibilityBox = bounds;
                    staticCopy.CollisionBox = bounds;
                }

                return staticCopy;

            case WadMoveable moveable:
                int index = RequireBone(moveable, bone);

                // A mesh exported from a moveable by Tomb Editor carries the offset of its bone in its name; the skeleton editor takes it out of the vertices the same way.
                RemoveExportedOffset(mesh);

                var moveableCopy = CopyMoveable(moveable);
                moveableCopy.Bones[index] = CopyBone(moveable.Bones[index]);
                moveableCopy.Bones[index].Mesh = mesh;

                return moveableCopy;

            default:
                throw new ArgumentException("A sprite sequence has no meshes.");
        }
    }

    /// <summary>Gets the mesh of a static, or of a bone of a moveable.</summary>
    /// <param name="wadObject">The object.</param>
    /// <param name="bone">The bone of a moveable, or <see langword="null"/> for a static.</param>
    /// <returns>The mesh.</returns>
    /// <exception cref="ArgumentException">The object is a sprite sequence, a bone is missing for a moveable, given for a static, or out of range.</exception>
    public static WadMesh GetMesh(IWadObject wadObject, int? bone)
    {
        switch (wadObject)
        {
            case WadStatic wadStatic:
                if (bone is not null)
                    throw new ArgumentException("A static has one mesh and no bones: leave out the bone.");

                return wadStatic.Mesh;

            case WadMoveable moveable:
                return moveable.Bones[RequireBone(moveable, bone)].Mesh;

            default:
                throw new ArgumentException("A sprite sequence has no meshes.");
        }
    }

    /// <summary>Gets the distinct meshes of an object: the bones in order, then the skin.</summary>
    /// <param name="wadObject">The object.</param>
    /// <returns>The meshes, each once.</returns>
    public static IReadOnlyList<WadMesh> GetMeshes(IWadObject wadObject)
    {
        IEnumerable<WadMesh?> meshes = wadObject switch
        {
            WadMoveable moveable => moveable.Bones.Select(static bone => bone.Mesh).Append(moveable.Skin),
            WadStatic wadStatic => [wadStatic.Mesh],
            _ => []
        };

        return [.. meshes.OfType<WadMesh>().Distinct()];
    }

    /// <summary>Gets the textures that the meshes of an object use, in the order of their first use.</summary>
    /// <param name="wadObject">The object.</param>
    /// <returns>The textures with the number of polygons that use each.</returns>
    public static IReadOnlyList<(WadTexture Texture, int Polygons)> GetTextures(IWadObject wadObject)
    {
        var order = new List<WadTexture>();
        var counts = new Dictionary<WadTexture, int>(ReferenceEqualityComparer.Instance);

        foreach (var poly in GetMeshes(wadObject).SelectMany(static mesh => mesh.Polys))
        {
            if (poly.Texture.Texture is not WadTexture texture)
                continue;

            if (counts.TryGetValue(texture, out int count))
            {
                counts[texture] = count + 1;
            }
            else
            {
                counts[texture] = 1;
                order.Add(texture);
            }
        }

        return [.. order.Select(texture => (texture, counts[texture]))];
    }

    /// <summary>Computes the fingerprint of the texture list of an object.</summary>
    /// <param name="textures">The list, as <see cref="GetTextures"/> made it.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string TextureFingerprint(IReadOnlyList<(WadTexture Texture, int Polygons)> textures)
    {
        var text = new StringBuilder();

        foreach (var (texture, polygons) in textures)
            _ = text.Append(texture.Hash.HashLow.ToString("x16", CultureInfo.InvariantCulture)).Append(texture.Hash.HashHigh.ToString("x16", CultureInfo.InvariantCulture)).Append(':').Append(polygons).Append(';');

        return Fingerprint(text.ToString());
    }

    /// <summary>Checks an image that replaces a texture of an object: its size, and that the areas that the polygons use fit into it.</summary>
    /// <param name="wadObject">The object.</param>
    /// <param name="texture">The texture that is replaced.</param>
    /// <param name="image">The new image.</param>
    /// <exception cref="ArgumentException">The image is larger than the mesh editor allows, or smaller than an area that a polygon uses.</exception>
    public static void RequireReplacementFits(IWadObject wadObject, WadTexture texture, ImageC image)
    {
        WadTextureFiles.RequireSize(image);

        foreach (var poly in GetMeshes(wadObject).SelectMany(static mesh => mesh.Polys).Where(poly => ReferenceEquals(poly.Texture.Texture, texture)))
        {
            foreach (var coordinate in poly.Texture.TexCoords)
            {
                if (coordinate.X > image.Width || coordinate.Y > image.Height)
                    throw new ArgumentException("The image is " + image.Width + " by " + image.Height + " pixels, smaller than the area that the polygons use on the texture.");
            }
        }
    }

    /// <summary>Replaces a texture in the polygons of the meshes of an object, in place.</summary>
    /// <param name="wadObject">The object.</param>
    /// <param name="texture">The texture that is replaced.</param>
    /// <param name="replacement">The new texture.</param>
    /// <returns>The number of polygons that changed.</returns>
    public static int ReplaceTexture(IWadObject wadObject, WadTexture texture, WadTexture replacement)
    {
        int changed = 0;

        foreach (var mesh in GetMeshes(wadObject))
        {
            for (int i = 0; i < mesh.Polys.Count; i++)
            {
                var poly = mesh.Polys[i];

                if (!ReferenceEquals(poly.Texture.Texture, texture))
                    continue;

                poly.Texture.Texture = replacement;
                mesh.Polys[i] = poly;
                changed++;
            }
        }

        return changed;
    }

    /// <summary>Computes a fingerprint of a text.</summary>
    /// <param name="text">The text that describes what the fingerprint covers.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Fingerprint(string text)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)), 0, 8);

    /// <summary>Checks the index of a bone of a moveable.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="bone">The index.</param>
    /// <returns>The index.</returns>
    /// <exception cref="ArgumentException">There is no index, or no such bone.</exception>
    public static int RequireBone(WadMoveable moveable, int? bone)
    {
        if (bone is not { } index)
            throw new ArgumentException("A moveable has a mesh per bone: give the bone, as object.get lists the bones.");

        if (index < 0 || index >= moveable.Bones.Count)
            throw new ArgumentException("The moveable has no bone " + index + "; it has " + moveable.Bones.Count + ".");

        return index;
    }

    private static void RemoveExportedOffset(WadMesh mesh)
    {
        if (mesh.Name is null || !mesh.Name.StartsWith("TeMov_", StringComparison.Ordinal))
            return;

        string[] tokens = mesh.Name.Split('_');

        if (tokens.Length < 5
            || !float.TryParse(tokens[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
            || !float.TryParse(tokens[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
            || !float.TryParse(tokens[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
        {
            return;
        }

        var offset = new Vector3(x, y, z);

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
            mesh.VertexPositions[i] -= offset;
    }

    // The minimum of a box in a wad holds the top, which is the larger Y. A box that the static has already may be in any order.
    private static void RequireOrdered(BoundingBox? box, BoundingBox current, string what)
    {
        if (box is not { } value || value == current)
            return;

        if (value.Minimum.X > value.Maximum.X || StaticBox.IsUpsideDown(value) || value.Minimum.Z > value.Maximum.Z)
            throw new ArgumentException("The " + what + " has a minimum that is larger than its maximum.");
    }

    private static bool SameProperties(LuaPropertyContainer first, LuaPropertyContainer second)
    {
        if (first.Count != second.Count)
            return false;

        return first.GetAll().All(pair => string.Equals(second.GetValue(pair.Key), pair.Value, StringComparison.Ordinal));
    }

    private static string DescribeNames(IReadOnlyList<LuaPropertyDefinition> definitions)
        => definitions.Count == 0 ? " It has none." : " Its properties are " + string.Join(", ", definitions.Select(static entry => entry.InternalName)) + ".";
}
