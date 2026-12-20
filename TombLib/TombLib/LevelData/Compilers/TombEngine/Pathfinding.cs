#nullable enable

using System;
using System.Linq;
using TombLib.LevelData.Compilers.Pathfinding;

namespace TombLib.LevelData.Compilers.TombEngine
{
    public sealed partial class LevelCompilerTombEngine
    {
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
                    foreach (TombEngineZone zoneType in Enum.GetValues<TombEngineZone>())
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
