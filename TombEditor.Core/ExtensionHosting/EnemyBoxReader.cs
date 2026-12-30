using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using EnemyZone = TombEditor.Extensions.EnemyZone;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Copies the pathfinding boxes into the records of the extensions.
/// </summary>
/// <param name="ids">Numbers the rooms.</param>
internal sealed class EnemyBoxReader(LevelIds ids)
{
    // The boxes stay the same after many edits, and only the revision is another one.
    private readonly ConditionalWeakTable<PathfindingPreview, Lazy<EnemyBox[]>> _copies = [];

    /// <summary>Reads on the UI thread what the copy needs from the level.</summary>
    /// <param name="preview">The boxes of the level as it is now.</param>
    /// <param name="revision">The revision of the level.</param>
    /// <returns>Makes the copy, on any thread.</returns>
    public Func<EnemyBoxes> Prepare(PathfindingPreview preview, long revision)
    {
        if (!_copies.TryGetValue(preview, out Lazy<EnemyBox[]>? copy))
        {
            (Room Room, int Width, int Length)[] rooms = [.. preview.Data.Rooms.Select(static room => (room, room.NumXSectors, room.NumZSectors))];

            // A copy that names its preview does not keep it: the table lets both go together.
            _copies.Add(preview, copy = new Lazy<EnemyBox[]>(() => Copy(preview, rooms)));
        }

        return () => new EnemyBoxes(revision, copy.Value)
        {
            Zones = [.. preview.Zones.Select(static zone => (EnemyZone)zone)],
            Warnings = [.. preview.Warnings.Select(Read)],
            IsBoxLimitReached = preview.BoxLimitReached,
            IsLinkLimitReached = preview.OverlapLimitReached
        };
    }

    private EnemyBox[] Copy(PathfindingPreview preview, (Room Room, int Width, int Length)[] rooms)
    {
        ILookup<int, EnemyBoxPart> parts = rooms.SelectMany(room => FindParts(preview.Data, room.Room, room.Width, room.Length)).ToLookup(static part => part.Box, static part => part.Part);
        bool isBlockedAtStart = EngineSpec.OfOrUnknown(preview.GameVersion).Enemies.BoxFlagBlocksFromStart;

        return [.. preview.Data.Boxes.Select((box, number) => new EnemyBox(number, ids.GetId(box.Room), preview.FloorOf(box))
        {
            Parts = [.. parts[number]],
            Links = [.. preview.OverlapsTo(number).Select(static overlap => new EnemyBoxLink(overlap.From) { IsJump = overlap.Jump, IsMonkeySwing = overlap.Monkey })],
            Zones = [.. preview.Zones.Select(zone => new EnemyBoxZone((EnemyZone)zone, preview.ZoneOf(zone, flipped: false, number), preview.ZoneOf(zone, flipped: true, number)))],
            IsSlope = box.Slope,
            IsBlockable = box.Blockable,
            IsBlockedAtStart = box.Blockable && isBlockedAtStart,
            IsWater = preview.IsInWater(number, flipped: false),
            IsWaterWhenFlipped = preview.IsInWater(number, flipped: true),
            IsShallowWater = box.Shallow,
            HasMonkeySwing = box.Monkey,
            IsThere = box.Unflipped,
            IsThereWhenFlipped = box.Flipped
        })];
    }

    private EnemyBoxWarning Read(PathfindingWarning warning)
        => new(ReadKind(warning.Kind)) { Place = warning.Room is null ? null : FindPlace(ids.GetId(warning.Room), warning.Sector) };

    private static FindingPlace FindPlace(RoomId room, VectorInt2? sector)
        => sector is { } known ? FindingPlace.Of(room, known.X, known.Y) : new FindingPlace(room);

    private static EnemyBoxWarningKind ReadKind(PathfindingWarningKind kind) => kind switch
    {
        PathfindingWarningKind.PortalLoop => EnemyBoxWarningKind.PortalLoop,
        PathfindingWarningKind.RoomOutsideMap => EnemyBoxWarningKind.RoomOutsideMap,
        PathfindingWarningKind.TooFewBoxes => EnemyBoxWarningKind.TooFewBoxes,
        PathfindingWarningKind.TooManyBoxes => EnemyBoxWarningKind.TooManyBoxes,
        PathfindingWarningKind.TooManyOverlaps => EnemyBoxWarningKind.TooManyLinks,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The warning has no name for extensions.")
    };

    // Covers the sectors of each box in a room with rectangles. A box that another one overlaps has not all sectors of its own rectangle.
    private IEnumerable<(int Box, EnemyBoxPart Part)> FindParts(PathfindingData data, Room room, int width, int length)
    {
        RoomId id = ids.GetId(room);
        var isDone = new bool[width, length];

        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < length; z++)
            {
                int box = data.SectorBox(room, x, z);

                if (isDone[x, z] || box == PathfindingData.NoBox)
                    continue;

                int endZ = z + 1;
                int endX = x + 1;

                while (endZ < length && IsFree(x, endZ))
                    endZ++;

                while (endX < width && Enumerable.Range(z, endZ - z).All(other => IsFree(endX, other)))
                    endX++;

                for (int doneX = x; doneX < endX; doneX++)
                {
                    for (int doneZ = z; doneZ < endZ; doneZ++)
                        isDone[doneX, doneZ] = true;
                }

                yield return (box, new EnemyBoxPart(id, new SectorArea(x, z, endX - x, endZ - z)));

                bool IsFree(int otherX, int otherZ)
                    => !isDone[otherX, otherZ] && data.SectorBox(room, otherX, otherZ) == box;
            }
        }
    }
}
