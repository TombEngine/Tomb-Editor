using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.ObjectProperties;
using TombLib.LuaProperties;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Copies what the wads and the sound catalogs of a level hold into the records that extensions read. It works on the thread of the caller, which must be the one that owns the level.
/// </summary>
public sealed class LevelWadReader
{
    /// <summary>Lists the objects and the sounds.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The list.</returns>
    public LevelWads Read(LevelSettings settings)
    {
        HashSet<int> chosen = [.. settings.SelectedSounds];

        return new LevelWads
        {
            Objects = [.. ReadMoveables(settings), .. ReadStatics(settings), .. ReadSequences(settings)],
            Sounds = [.. settings.GlobalSoundMap.Select(sound => new LevelSound(sound.Id, sound.Name ?? string.Empty) { IsIncluded = chosen.Contains(sound.Id), SampleCount = sound.Samples.Count })]
        };
    }

    /// <summary>Finds an object in the wads of a level.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="slot">The slot.</param>
    /// <returns>The object and the name of its slot, or <see langword="null"/> when no wad has it.</returns>
    public (IWadObject Content, string Name)? Find(LevelSettings settings, WadSlot slot)
    {
        IWadObject? content = slot.Kind switch
        {
            WadObjectKind.Moveable => settings.WadTryGetMoveable(new WadMoveableId(slot.Number)),
            WadObjectKind.Static => settings.WadTryGetStatic(new WadStaticId(slot.Number)),
            WadObjectKind.SpriteSequence => settings.WadGetAllSpriteSequences().GetValueOrDefault(new WadSpriteSequenceId(slot.Number)),
            _ => null
        };

        return content is null ? null : (content, WadSlots.GetName(slot, settings.GameVersion));
    }

    private static IEnumerable<LevelWadObject> ReadMoveables(LevelSettings settings) => settings.WadGetAllMoveables().Values.Select(moveable => Create(moveable, settings) with
    {
        MeshCount = moveable.Bones.Count,
        PolygonCount = moveable.Bones.Sum(static bone => bone.Mesh?.Polys.Count ?? 0) + (moveable.Skin?.Polys.Count ?? 0),
        Animations = [.. moveable.Animations.Select(static animation => new WadAnimationInfo(animation.Name ?? string.Empty, CountPlayedFrames(animation), animation.StateId))],
        LuaProperties = ReadProperties(new MoveableInstance { WadObjectId = moveable.Id }, settings)
    });

    // The compilers write the end frame of the animation, or the last frame that its key frames give when that is earlier.
    private static int CountPlayedFrames(WadAnimation animation)
        => Math.Min(animation.EndFrame + 1, animation.GetRealNumberOfFrames());

    private static IEnumerable<LevelWadObject> ReadStatics(LevelSettings settings) => settings.WadGetAllStatics().Values.Select(wadStatic => Create(wadStatic, settings) with
    {
        MeshCount = 1,
        PolygonCount = wadStatic.Mesh.Polys.Count,
        Shatters = PlaceableCategories.IsShatterable(settings.GameVersion, wadStatic),
        LuaProperties = ReadProperties(new StaticInstance { WadObjectId = wadStatic.Id }, settings)
    });

    private static IEnumerable<LevelWadObject> ReadSequences(LevelSettings settings)
        => settings.WadGetAllSpriteSequences().Values.Select(sequence => Create(sequence, settings) with { SpriteCount = sequence.Sprites.Count });

    private static LevelWadObject Create(IWadObject content, LevelSettings settings)
    {
        WadSlot slot = WadSlots.GetSlot(content.Id);
        string[] files = [.. settings.Wads.Where(wad => wad.Wad?.TryGet(content.Id) is not null).Select(wad => settings.MakeAbsolute(wad.Path))];

        return new LevelWadObject(slot, WadSlots.GetName(slot, settings.GameVersion), files[0]) { Files = files, Category = GetCategory(slot, settings.GameVersion) };
    }

    // A catalog can name a category that the program does not know.
    private static string GetCategory(WadSlot slot, TRVersion.Game engine) => slot.Kind switch
    {
        WadObjectKind.Moveable => (PlaceableCategories.OfMoveable(engine, slot.Number), TrCatalog.GetMoveableCategory(engine, slot.Number)) switch
        {
            (PlaceableCategory.Other, { Length: > 0 } named) => named,
            (PlaceableCategory known, _) => known.ToString()
        },
        WadObjectKind.Static => TrCatalog.GetStaticCategory(engine, slot.Number) ?? string.Empty,
        _ => string.Empty
    };

    private static IReadOnlyList<LuaPropertyInfo> ReadProperties(ItemInstance item, LevelSettings settings)
    {
        if (!settings.Engine.Objects.HasLuaProperties)
            return [];

        LuaPropertyContainer? defaults = ItemLuaProperties.WadDefaults(item, settings);

        return
        [
            .. ItemLuaProperties.Definitions(item, settings).Select(definition =>
                new LuaPropertyInfo(definition.InternalName, definition.DisplayName, definition.Type.ToString(), ItemLuaProperties.DefaultOf(definition, defaults)) { Choices = [.. definition.EnumValues] })
        ];
    }
}
