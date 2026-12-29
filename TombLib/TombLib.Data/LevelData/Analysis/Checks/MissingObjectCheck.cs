#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks that the game has every placed object: moveables, static meshes and room sprites that no loaded wad has, and imported geometry without a model.
/// </summary>
/// <remarks>
/// The compilers leave a missing moveable out and point the triggers that name it at another object, and they write a missing static so that the engine has nothing to draw, or leave it out.
/// The missing objects of a kind are one finding per room, so a level whose wad was swapped does not bury the other problems. A missing Lara is the finding of <see cref="LaraCheck"/>.
/// </remarks>
public sealed class MissingObjectCheck : ILevelCheck
{
    private static readonly FindingFormat s_moveable = new("Missing.Moveable", "The moveable {0} is in no loaded wad, so the game does not have it. {1}");
    private static readonly FindingFormat s_static = new("Missing.Static", "The static mesh {0} is in no loaded wad, so the game does not have it. {1}");
    private static readonly FindingFormat s_sprite = new("Missing.Sprite", "The sprite of the sequence {0}, frame {1}, is in no loaded wad, so the game does not have it. {2}");
    private static readonly FindingFormat s_geometry = new("Missing.Geometry", "The imported geometry has no model, so the game does not have it. {0}");
    private static readonly FindingFormat s_loadWad = new("Missing.LoadWad", "Load a wad that has the object, replace the object with one that the wads have, or delete it.");
    private static readonly FindingFormat s_giveModel = new("Missing.GiveModel", "Give the object a model, or delete it.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "missing";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Missing.Name", "Missing objects");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Missing.Description",
        "Looks for placed objects that no loaded wad has, and imported geometry without a model.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => level.ExistingRooms.SelectMany(room => Check(room, level.Settings));

    private static IEnumerable<LevelFinding> Check(Room room, LevelSettings settings)
    {
        return room.Objects
            .Where(instance => IsMissing(instance, settings))
            .GroupBy(KindOf)
            .Select(kind => Finding(room, [.. kind]));
    }

    private static bool IsMissing(PositionBasedObjectInstance instance, LevelSettings settings)
    {
        return instance switch
        {
            MoveableInstance moveable when moveable.WadObjectId == WadMoveableId.Lara => false,

            // A sprite does nothing in an engine without room sprites, whatever the wads hold.
            SpriteInstance sprite => settings.Engine.Objects.HasRoomSprites && !sprite.SpriteIsValid,
            _ => MissingObjects.IsMissing(instance, settings)
        };
    }

    private static string KindOf(PositionBasedObjectInstance instance)
    {
        return instance switch
        {
            ItemInstance item => item.ItemType.IsStatic + " " + item.ItemType,
            SpriteInstance sprite => $"{sprite.Sequence} {sprite.Frame}",
            _ => string.Empty
        };
    }

    private static LevelFinding Finding(Room room, IReadOnlyList<PositionBasedObjectInstance> objects)
    {
        FindingText places = PlacedObjects.Describe(objects);

        FindingText message = objects[0] switch
        {
            ItemInstance item => (item.ItemType.IsStatic ? s_static : s_moveable).With(item.ItemType, places),
            SpriteInstance sprite => s_sprite.With(sprite.Sequence, sprite.Frame, places),
            _ => s_geometry.With(places)
        };

        return new LevelFinding(CheckId, LevelFindingSeverity.Error, room, objects[0].SectorPosition, message, objects[0] is ImportedGeometryInstance ? s_giveModel : s_loadWad)
        {
            Object = objects[0],
            Places = PlacedObjects.Places(objects)
        };
    }
}
