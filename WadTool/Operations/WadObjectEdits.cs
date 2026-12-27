#nullable enable

using System;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>
/// The changes of single objects without an editor: new instances that replace an object in its slot, so the undo history, which compares the instances of the slots, records them.
/// </summary>
/// <remarks>
/// An edit never changes the instance that is in the wad: it changes a copy and puts the copy into the slot, as the skeleton editor does. The copy shares what the edit does not touch (the
/// meshes, the bones and the animations that stay), so it costs little, and the old instance, which the undo step keeps, stays as it was.
/// </remarks>
internal static class WadObjectEdits
{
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
}
