#nullable enable

using System.Linq;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers
{
    public sealed partial class LevelCompilerClassicTR
    {
        private PathfindingData? _pathfinding;

        private void BuildPathFindingData()
        {
            ReportProgress(48, "Building pathfinding data");

            // Check for any rooms outside of map bounds
            if (_sortedRooms.Any(r => r != null && (r.Position.X < 0 || r.Position.Z < 0)))
                _progressReporter.ReportWarn("Some rooms are out of map bounds. This will cause pathfinding issues. " +
                    "Place all rooms within 2D map bounds.");

            // Fix monkey on portals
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

            var rules = new ClassicPathfindingRules(_level.Settings.GameVersion, _limits[Limit.BoxLimit], _limits[Limit.OverlapLimit]);
            PathfindingData pathfinding = PathfindingGenerator.Generate(_sortedRooms, rules, _progressReporter);
            _pathfinding = pathfinding;

            WriteSectorBoxes(pathfinding);

            // The bits of an overlap as TRX reads them (BOX_END_BIT, BOX_OVERLAP_JUMP and BOX_OVERLAP_MONKEY in pathing/box.c): the engines
            // read the jump and monkey bits from TR4 on, where they leave eleven bits for the box number.
            bool overlapFlags = _level.Settings.GameVersion.Native() >= TRVersion.Game.TR4;
            _overlaps = pathfinding.Overlaps.Select(overlap => (ushort)(overlap.Box
                | (overlapFlags && overlap.Jump ? 0x0800 : 0)
                | (overlapFlags && overlap.Monkey ? 0x2000 : 0)
                | (overlap.End ? 0x8000 : 0))).ToArray();

            // The top bit of the overlap index marks a blockable box (M_BLOCKABLE in level/sections/pathing.c of TRX).
            _boxes = pathfinding.Boxes.Select(box => new tr_box
            {
                Xmin = (byte)box.Xmin,
                Xmax = (byte)box.Xmax,
                Zmin = (byte)box.Zmin,
                Zmax = (byte)box.Zmax,
                TrueFloor = (short)-Clicks.ToWorld(box.Height),
                OverlapIndex = (ushort)((CompiledOverlapIndex(box) & _legacyOverlapIndexMask) | (box.Blockable ? 0x8000 : 0))
            }).ToArray();

            // The zones in the order of the level: skeletons, small enemies, crocodiles, humans and flyers.
            _zones = Enumerable.Range(0, _boxes.Length).Select(i => new tr_zone
            {
                GroundZone1_Normal = (ushort)pathfinding.Zone(0, false, i),
                GroundZone2_Normal = (ushort)pathfinding.Zone(1, false, i),
                GroundZone3_Normal = (ushort)pathfinding.Zone(2, false, i),
                GroundZone4_Normal = (ushort)pathfinding.Zone(3, false, i),
                FlyZone_Normal = (ushort)pathfinding.Zone(4, false, i),
                GroundZone1_Alternate = (ushort)pathfinding.Zone(0, true, i),
                GroundZone2_Alternate = (ushort)pathfinding.Zone(1, true, i),
                GroundZone3_Alternate = (ushort)pathfinding.Zone(2, true, i),
                GroundZone4_Alternate = (ushort)pathfinding.Zone(3, true, i),
                FlyZone_Alternate = (ushort)pathfinding.Zone(4, true, i)
            }).ToArray();

            ReportProgress(52, "    Number of boxes/zones: " + _boxes.Length);
            ReportProgress(52, "    Number of overlaps: " + _overlaps.Length);

            if (_boxes.Length < _limits[Limit.BoxMinCount])
                _progressReporter.ReportWarn("Level has too few boxes. Add some room geometry or game may crash.");

            var boxLimit = _limits[Limit.BoxLimit];
            if (_boxes.Length >= boxLimit)
                _progressReporter.ReportWarn("Box limit is reached, maximum is " + boxLimit + ". Game may crash. Reduce level size or split it.");

            var overlapLimit = _limits[Limit.OverlapLimit] - 2;
            if (_overlaps.Length >= overlapLimit)
                _progressReporter.ReportWarn("Overlap limit is reached, maximum is " + overlapLimit + ". Game may crash. Reduce level size or split it.");
        }

        // The box of a sector shares its word with the footstep sound from TR3 on, and 0x7FF (TR3 on) or 0xFFFF stand for no box. TRX reads the box
        // from bits 4 to 14 and takes 0x7FF as no box (Level_Section_ReadRooms in level/sections/rooms.c).
        private void WriteSectorBoxes(PathfindingData pathfinding)
        {
            bool withSound = _level.Settings.GameVersion.Native() >= TRVersion.Game.TR3;
            int noBox = withSound ? 0x7FF : 0xFFFF;

            foreach (Room room in pathfinding.Rooms)
            {
                tr_room tempRoom = _tempRooms[room];

                for (int x = 0; x < room.NumXSectors; x++)
                {
                    for (int z = 0; z < room.NumZSectors; z++)
                    {
                        int box = pathfinding.SectorBox(room, x, z);
                        int value = box == PathfindingData.NoBox ? noBox : box;
                        ref tr_room_sector sector = ref tempRoom.Sectors[tempRoom.NumZSectors * x + z];

                        sector.BoxIndex = withSound ? (ushort)((sector.BoxIndex & 0x0F) | (value << 4)) : (ushort)value;
                    }
                }
            }
        }

        // The level marks a box without overlaps with the last overlap index the engine can hold.
        private int CompiledOverlapIndex(PathfindingBox box)
            => box.OverlapIndex == PathfindingBox.NoOverlaps ? _limits[Limit.OverlapLimit] - 1 : box.OverlapIndex;
    }
}
