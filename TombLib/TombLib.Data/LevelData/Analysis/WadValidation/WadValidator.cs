#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Analysis.WadValidation;

/// <summary>
/// Checks the objects of a wad against its game version and reports what the game would not get as the wad holds it. Each check is one that WadTool or the level compilers already
/// make, so the report says before a compile what the compile would drop, cut or fix up.
/// </summary>
/// <remarks>
/// <para>
/// The checks and where each rule comes from:
/// </para>
/// <list type="bullet">
/// <item>The slot of a moveable or a sprite sequence is one that the catalog of the game version lists, as the Select Slot window of WadTool offers them. Statics are not checked: the
/// catalogs list all statics of TR4 but only the shatter statics of TombEngine and none of the other games.</item>
/// <item>The end frame, the next animation and the next frame of each animation, and the ranges, next animations and next frames of its state changes, by
/// <see cref="WadAnimationRules"/>, which the Animation Fixer repairs. The level compilers cut an end frame at the last frame, set a missing next animation to the first animation of
/// the moveable and drop a state change to a missing animation.</item>
/// <item>Each key frame rotates as many bones as the moveable has, as the animation commands of WadTool require of a new or imported animation.</item>
/// <item>The key frames of an animation fit the frame size of the classic level formats, one byte that counts words (<see cref="ClassicMaxFrameWords"/>); the classic compiler fails
/// on a longer frame.</item>
/// <item>An animation command is one that the game version has; the classic compiler leaves out the commands of TombEngine.</item>
/// <item>The lighting data of the meshes, and the faces whose texture the classic texture packer leaves out (<see cref="ClassicTexturePageSize"/>), as the mesh conversion of the level
/// compilers checks them.</item>
/// <item>The images of the sprites fit the largest sprite that the compiler of the game version packs.</item>
/// <item>The meshes and boxes of an object lie within the distance from its origin that the level file holds (<see cref="ObjectReach"/>).</item>
/// </list>
/// <para>
/// The problems come in the order of the objects (the moveables, then the statics, then the sprite sequences, each by slot), and within an object in the order of its animations,
/// meshes and sprites. The check needs the catalogs to be loaded.
/// </para>
/// </remarks>
public static class WadValidator
{
    /// <summary>
    /// The edge of a texture page of the classic games, in pixels. The classic texture packer leaves out a face whose texture spans more than this in either direction
    /// (<c>TexInfoManager.AddTexture</c>), and the classic sprite packer leaves out a larger sprite (<c>ClassicSpritePackingRules</c>).
    /// </summary>
    public const int ClassicTexturePageSize = 256;

    /// <summary>
    /// The most 16-bit words that a key frame of the classic level formats can have: the frame size of an animation is one byte (<c>tr_animation.FrameSize</c>), and the classic
    /// compiler fails on a longer frame.
    /// </summary>
    public const int ClassicMaxFrameWords = byte.MaxValue;

    /// <summary>Checks the objects of a wad.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="objects">The objects to check, or <see langword="null"/> for every object of the wad. An id that the wad does not have is skipped.</param>
    /// <returns>The problems, in the order of the objects; empty when nothing is wrong.</returns>
    public static IReadOnlyList<WadProblem> Validate(Wad2 wad, IEnumerable<IWadObjectId>? objects = null)
    {
        var wanted = objects is null ? null : new HashSet<IWadObjectId>(objects);
        var version = wad.GameVersion;
        var engine = EngineSpec.OfOrUnknown(version);
        var problems = new List<WadProblem>();

        var moveableSlots = TrCatalog.GetAllMoveables(version);

        foreach (var moveable in wad.Moveables.Values.Where(moveable => wanted?.Contains(moveable.Id) ?? true))
        {
            CheckSlot(moveable.Id, moveableSlots, version, problems);
            WadAnimationChecks.Check(moveable, version, problems);

            for (int bone = 0; bone < moveable.Bones.Count; bone++)
                WadMeshChecks.Check(moveable.Bones[bone].Mesh, moveable.Id, bone, version, problems);

            CheckReach(moveable.Id, ObjectReach.ProblemOf(moveable, engine), problems);
        }

        foreach (var wadStatic in wad.Statics.Values.Where(wadStatic => wanted?.Contains(wadStatic.Id) ?? true))
        {
            WadMeshChecks.Check(wadStatic.Mesh, wadStatic.Id, null, version, problems);
            CheckReach(wadStatic.Id, ObjectReach.ProblemOf(wadStatic, engine), problems);
        }

        var sequenceSlots = TrCatalog.GetAllSpriteSequences(version);

        foreach (var sequence in wad.SpriteSequences.Values.Where(sequence => wanted?.Contains(sequence.Id) ?? true))
        {
            CheckSlot(sequence.Id, sequenceSlots, version, problems);
            CheckSprites(sequence, version, problems);
        }

        return problems;
    }

    /// <summary>Gets the largest width and height of a sprite image that the level compiler of a game version packs.</summary>
    /// <param name="version">The game version of the wad.</param>
    /// <returns>The size in pixels: a texture page of the classic games, or the texture page limit of the catalog of TombEngine.</returns>
    public static int MaxSpriteSize(TRVersion.Game version)
        => EngineSpec.OfOrUnknown(version).Textures.PageLimit is { } limit ? TrCatalog.GetLimit(version, limit) : ClassicTexturePageSize;

    private static void CheckSlot(IWadObjectId id, IDictionary<uint, string> slots, TRVersion.Game version, List<WadProblem> problems)
    {
        uint typeId = id is WadMoveableId moveable ? moveable.TypeId : ((WadSpriteSequenceId)id).TypeId;

        // A catalog that lists nothing of the kind cannot tell a slot from another.
        if (slots.Count == 0 || slots.ContainsKey(typeId))
            return;

        string kind = id is WadMoveableId ? "moveable" : "sprite sequence";

        problems.Add(new WadProblem(
            WadProblemSeverity.Error,
            WadProblemKind.UnknownSlot,
            id,
            "The catalog of " + version + " has no " + kind + " slot " + typeId + ", so the game has no object for it. Move it to a slot of the game."));
    }

    private static void CheckReach(IWadObjectId id, FindingText? problem, List<WadProblem> problems)
    {
        if (problem is not null)
            problems.Add(new WadProblem(WadProblemSeverity.Error, WadProblemKind.ReachTooFar, id, problem.ToString()));
    }

    private static void CheckSprites(WadSpriteSequence sequence, TRVersion.Game version, List<WadProblem> problems)
    {
        int maxSize = MaxSpriteSize(version);

        for (int index = 0; index < sequence.Sprites.Count; index++)
        {
            var image = sequence.Sprites[index].Texture.Image;

            if (image.Width <= maxSize && image.Height <= maxSize)
                continue;

            problems.Add(new WadProblem(
                WadProblemSeverity.Error,
                WadProblemKind.SpriteTooLarge,
                sequence.Id,
                "Sprite " + index + " is " + image.Width + " by " + image.Height + " pixels; the level compiler of " + version + " packs sprites of at most " + maxSize + " by "
                + maxSize + " and leaves this one out.")
            {
                Sprite = index
            });
        }
    }
}
