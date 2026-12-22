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
    /// <summary>The id of the check.</summary>
    public const string CheckId = "missing";

    private const int MaxSectors = 10;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Missing objects: placed moveables, static meshes and room sprites that no loaded wad has, and imported geometry without a model. The game does not have them, and a trigger that "
            + "names a missing moveable acts on another object. Each kind of object is one finding per room.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => level.ExistingRooms.SelectMany(room => Check(room, level.Settings));

    private static IEnumerable<LevelFinding> Check(Room room, LevelSettings settings)
    {
        return room.Objects
            .Where(instance => IsMissing(instance, settings))
            .GroupBy(NameOf)
            .Select(kind => Finding(room, kind.Key, [.. kind]));
    }

    private static bool IsMissing(PositionBasedObjectInstance instance, LevelSettings settings)
    {
        return instance switch
        {
            MoveableInstance moveable when moveable.WadObjectId == WadMoveableId.Lara => false,

            // Later engines have no room sprites, so a sprite does nothing there, whatever the wads hold.
            SpriteInstance sprite => settings.GameVersion.Native() <= TRVersion.Game.TR2 && !sprite.SpriteIsValid,
            _ => MissingObjects.IsMissing(instance, settings)
        };
    }

    private static string NameOf(PositionBasedObjectInstance instance)
    {
        return instance switch
        {
            ItemInstance item => (item.ItemType.IsStatic ? "static mesh " : "moveable ") + item.ItemType,
            SpriteInstance sprite => $"sprite of the sequence {sprite.Sequence}, frame {sprite.Frame},",
            _ => "imported geometry"
        };
    }

    private static LevelFinding Finding(Room room, string name, IReadOnlyList<PositionBasedObjectInstance> objects)
    {
        VectorInt2[] sectors = [.. objects.Select(static instance => instance.SectorPosition).Distinct()];
        string where = string.Join(", ", sectors.Take(MaxSectors).Select(static sector => $"({sector.X}, {sector.Y})"));

        if (sectors.Length > MaxSectors)
            where += " and " + (sectors.Length - MaxSectors) + " more";

        bool isGeometry = objects[0] is ImportedGeometryInstance;
        string cause = isGeometry ? "has no model" : "is in no loaded wad";
        string count = objects.Count == 1 ? "It is placed" : $"It is placed {objects.Count} times in the room,";

        return new LevelFinding(CheckId, LevelFindingSeverity.Error, room, sectors[0],
            $"The {name} {cause}, so the game does not have it. {count} at {where}.",
            isGeometry
                ? "Give the object a model, or delete it."
                : "Load a wad that has the object, replace the object with one that the wads have, or delete it.");
    }
}
