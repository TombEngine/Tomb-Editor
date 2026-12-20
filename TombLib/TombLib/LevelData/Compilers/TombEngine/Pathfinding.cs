#nullable enable

using System;
using System.Linq;
using TombLib.LevelData.Compilers.Pathfinding;

namespace TombLib.LevelData.Compilers.TombEngine
{
    public sealed partial class LevelCompilerTombEngine
    {
        /// <summary>
        /// Defines the movement capabilities of different enemy types.
        /// Each zone type creates separate connectivity groups for AI pathfinding.
        ///
        /// The zone system allows quick lookup: if two boxes have the same zone number
        /// for a given ZoneType, an enemy of that type can pathfind between them.
        /// </summary>
        public enum ZoneType
        {
            /// <summary>
            /// Zone 0: Skeleton-type enemies.
            /// - Can climb 1 click (256 units) height difference
            /// - Can jump across 1-2 sector gaps
            /// - Cannot enter water
            /// - Cannot use monkey swing
            /// Examples: Skeletons in TR4/TR5
            /// </summary>
            Skeleton,

            /// <summary>
            /// Zone 1: Basic ground enemies.
            /// - Can climb 1 click (256 units) height difference
            /// - Cannot jump gaps
            /// - Cannot enter water
            /// - Cannot use monkey swing
            /// Examples: Scorpions, mummies, dogs, wild boars
            /// </summary>
            Basic,

            /// <summary>
            /// Zone 2: Underwater enemies.
            /// - Stay in water only (cannot go on land)
            /// - No step height limit (act like flyers in water)
            /// - Can traverse slopes
            /// Examples: Fish, piranhas
            /// </summary>
            Water,

            /// <summary>
            /// Zone 3: Amphibious enemies.
            /// - Can cross water/land boundary freely
            /// - On land: can climb 1 click height difference
            /// - In water: no step limit (act like flyers)
            /// - Can traverse slopes in water
            /// Examples: Crocodiles
            /// </summary>
            Amphibious,

            /// <summary>
            /// Zone 4: Human-type enemies (most capable).
            /// - Can climb 4 clicks (1024 units = 1 sector) height difference
            /// - Can jump across 1-2 sector gaps
            /// - Can use monkey swing to cross water boundaries
            /// - Cannot enter water otherwise
            /// Examples: Baddy 1 &amp; 2, guards, soldiers
            /// </summary>
            Human,

            /// <summary>
            /// Zone 5: Flying enemies.
            /// - No height restrictions
            /// - Cannot enter water rooms
            /// - Can traverse any land terrain regardless of slopes
            /// Examples: Bats, harpies, demigods (flying mode)
            /// </summary>
            Flyer
        }

        /// <summary>The flags of a box in the level file, as TombEngine reads them (<c>Game/control/box.h</c>). The engine calls
        /// <see cref="Splitter"/> <c>BLOCKABLE</c> and blocks every such box when the level loads (<c>LoadBoxes</c> in
        /// <c>Specific/level.cpp</c>).</summary>
        public static class BoxFlags
        {
            public const int Water = 0x0200;
            public const int Shallow = 0x0400;
            public const int Blocked = 0x4000;
            public const int Splitter = 0x8000;
        }

        /// <summary>The flags of an overlap in the level file, as TombEngine reads them (<c>Game/control/box.h</c>).</summary>
        public static class OverlapFlags
        {
            public const int Jump = 0x0800;
            public const int Monkey = 0x2000;
            public const int AmphibiousTraversable = 0x4000;
            public const int End = 0x8000;
        }

        private void BuildPathFindingData()
        {
            ReportProgress(48, "Building pathfinding data");

            // When a sector has a floor portal, the monkey swing flag may be defined in a room below.
            // This pass ensures monkey swing info is correctly propagated through portal chains.
            foreach (var fixRoom in _tempRooms.Values)
            {
                for (int x = 0; x < fixRoom.NumXSectors; x++)
                {
                    for (int z = 0; z < fixRoom.NumZSectors; z++)
                    {
                        var sector = fixRoom.AuxSectors[x, z];
                        if (sector.FloorPortal != null)
                            sector.Monkey = FindMonkeyFloor(fixRoom.OriginalRoom, x, z);
                    }
                }
            }

            PathfindingData pathfinding = PathfindingGenerator.Generate(_level.Rooms, PathfindingRules.ForGame(TRVersion.Game.TombEngine), _progressReporter);

            foreach (Room room in pathfinding.Rooms)
            {
                TombEngineRoom tempRoom = _tempRooms[room];

                for (int x = 0; x < room.NumXSectors; x++)
                {
                    for (int z = 0; z < room.NumZSectors; z++)
                        tempRoom.Sectors[tempRoom.NumZSectors * x + z].BoxIndex = pathfinding.SectorBox(room, x, z);
                }
            }

            _overlaps = pathfinding.Overlaps.Select(overlap => new TombEngineOverlap
            {
                Box = overlap.Box,
                Flags = (overlap.Jump ? OverlapFlags.Jump : 0)
                    | (overlap.Monkey ? OverlapFlags.Monkey : 0)
                    | (IsAmphibiousTraversable(pathfinding, overlap) ? OverlapFlags.AmphibiousTraversable : 0)
                    | (overlap.End ? OverlapFlags.End : 0)
            }).ToList();

            _boxes = pathfinding.Boxes.Select(box => new TombEngineBox
            {
                Xmin = box.Xmin,
                Xmax = box.Xmax,
                Zmin = box.Zmin,
                Zmax = box.Zmax,
                TrueFloor = -box.Height,
                OverlapIndex = box.OverlapIndex,
                Flags = (box.Blockable ? BoxFlags.Splitter : 0) | (box.Water ? BoxFlags.Water : 0) | (box.Shallow ? BoxFlags.Shallow : 0)
            }).ToList();

            // One zone group per box: the zone of every zone type with the flip maps off and on.
            _zones = Enumerable.Range(0, _boxes.Count).Select(i =>
            {
                var group = new TombEngineZoneGroup();

                for (int flipped = 0; flipped < 2; flipped++)
                {
                    foreach (ZoneType zoneType in Enum.GetValues<ZoneType>())
                        group.Zones[flipped][(int)zoneType] = pathfinding.Zone((int)zoneType, flipped == 1, i);
                }

                return group;
            }).ToList();

            ReportProgress(52, "    Number of boxes/zones: " + _boxes.Count);
            ReportProgress(52, "    Number of overlaps: " + _overlaps.Count);
        }

        private static bool IsAmphibiousTraversable(PathfindingData pathfinding, PathfindingOverlap overlap)
            => TombEnginePathfindingRules.IsAmphibiousTraversable(pathfinding.Boxes[overlap.From], pathfinding.Boxes[overlap.Box]);
    }
}
