using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Compilers.Collision;
using TombLib.LevelData.Compilers.Objects;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Triggers;

namespace TombLib.LevelData.Compilers.TombEngine
{
    public sealed partial class LevelCompilerTombEngine
    {
        private const ushort _fdTimerMask = 0x00FF;
        private const ushort _fdFunctionMask = 0x03FF;
        private const ushort _fdOneShotBit = 0x0100;
        private const ushort _fdEndBit = 0x8000;

        private void BuildFloorData()
        {
            ReportProgress(53, "Building floordata");
            SectorTriggers.ReportUnsupported(_level.Settings, _level.ExistingRooms, _progressReporter);

            for (var i = 0; i < _level.Rooms.Length; i++)
            {
                var room = _level.Rooms[i];
                if (room == null)
                    continue;

                var tempRoom = _tempRooms[room];

                for (var x = 0; x < room.NumXSectors; x++)
                {
                    for (var z = 0; z < room.NumZSectors; z++)
                    {
                        Sector sector = room.Sectors[x, z];

                        // Build sector info
                        var compiledSector = GetSector(tempRoom, x, z);
                        compiledSector.TriggerIndex = -1;

                        if (sector.IsFullWall)
                        {
                            // Sector is a complete wall

                            if (sector.WallPortal == null || sector.WallPortal.Opacity == PortalOpacity.SolidFaces)
                            {
                                var ceilingPortalAssigned = false;

                                for (var xAround = Math.Max(0, x - 1); !ceilingPortalAssigned && xAround <= Math.Min(room.NumXSectors - 1, x + 1); ++xAround)
                                {
                                    for (var zAround = Math.Max(0, z - 1); !ceilingPortalAssigned && zAround <= Math.Min(room.NumZSectors - 1, z + 1); ++zAround)
                                    {
                                        if (xAround == x && zAround == z)
                                            continue;

                                        if (ceilingPortalAssigned)
                                            continue;

                                        var ceilingPortal = room.Sectors[xAround, zAround].CeilingPortal;
                                        if (ceilingPortal == null)
                                            continue;

                                        var adjoiningRoom = ceilingPortal.AdjoiningRoom;
                                        var pos = new VectorInt2(x, z);
                                        var adjoiningSector = adjoiningRoom.GetSectorTry(pos + room.SectorPos - adjoiningRoom.SectorPos);

                                        if (adjoiningSector != null)
                                        {
                                            compiledSector.CeilingCollision.Portals[0] = _roomRemapping[adjoiningRoom];
                                            compiledSector.CeilingCollision.Portals[1] = compiledSector.CeilingCollision.Portals[0];
                                            ceilingPortalAssigned = true;
                                        }
                                    }
                                }

                                if ((x == 0 || x == room.NumXSectors - 1) && (z == 0 || z == room.NumZSectors - 1))
                                {
                                    var x2 = x == 0 ? 1 : room.NumXSectors - 2;
                                    var z2 = z == 0 ? 1 : room.NumZSectors - 2;
                                    for (var b = 0; b < 2; ++b)
                                    {
                                        var neighborSector = b == 0 ? room.Sectors[x2, z] : room.Sectors[x, z2];

                                        if (neighborSector.WallPortal != null && neighborSector.WallPortal.Opacity != PortalOpacity.SolidFaces)
                                        {
                                            var adjoiningRoom = neighborSector.WallPortal.AdjoiningRoom;
                                            var pos = new VectorInt2(x, z);

                                            // The sector comes from the room that is in the game together with this one, but the level file always names the base room.
                                            var adjoiningSector = PortalNeighbors.RoomBehind(neighborSector.WallPortal).GetSectorTry(pos + room.SectorPos - adjoiningRoom.SectorPos);

                                            if (adjoiningSector != null && (adjoiningSector.Type != SectorType.BorderWall || adjoiningSector.WallPortal != null && adjoiningSector.WallPortal.Opacity != PortalOpacity.SolidFaces))
                                            {
                                                compiledSector.WallPortal = _roomRemapping[adjoiningRoom];
                                                break;
                                            }
                                        }
                                    }
                                }
                            }
                            else
                            {
                                compiledSector.WallPortal = _roomRemapping[sector.WallPortal.AdjoiningRoom];
                            }

                            compiledSector.FloorCollision.Planes[0].Z = -room.Position.Y;
                            compiledSector.FloorCollision.Planes[1].Z = -room.Position.Y;
                            compiledSector.CeilingCollision.Planes[0].Z = -room.Position.Y;
                            compiledSector.CeilingCollision.Planes[1].Z = -room.Position.Y;
                        }
                        else
                        {
                            // Sector is not a complete wall

                            var (floorShape, ceilingShape) = RoomSectorShape.Read(room, new VectorInt2(x, z), SectorShapeRules.TombEngine);

                            // Floor collision
                            BuildFloorDataCollision(floorShape, false, room, new VectorInt2(x, z));

                            // Ceiling collision
                            BuildFloorDataCollision(ceilingShape, true, room, new VectorInt2(x, z));

                            // Triggers
                            var triggers = BuildTriggers(room, sector, new VectorInt2(x, z));
                            if (triggers.Count != 0)
                            {
                                compiledSector.TriggerIndex = checked((ushort)_floorData.Count);
                                _floorData.AddRange(triggers);
                            }
                        }

                        // Update the sector
                        SaveSector(tempRoom, x, z, compiledSector);
                    }
                }
            }

            ReportProgress(58, "    Floordata size: " + _floorData.Count * 2 + " bytes");
        }

        private List<ushort> BuildTriggers(Room room, Sector sector, VectorInt2 pos)
        {
            var result = new List<ushort>();

            // Collect all valid triggers, the setup trigger first
            List<TriggerInstance> triggers = SectorTriggers.Of(_level.Settings, room, sector, pos, _progressReporter);

            if (triggers.Count > 0)
            {
                var setupTrigger = triggers[0];

                // Trigger type and setup are coming from the found setup trigger.
                // Other triggers are needed only for action.

                ushort trigger1 = 0;
                switch (setupTrigger.TriggerType)
                {
                    case TriggerType.Trigger:
                        trigger1 |= 0x00 << 8;
                        break;
                    case TriggerType.Pad:
                        trigger1 |= 0x01 << 8;
                        break;
                    case TriggerType.Switch:
                        trigger1 |= 0x02 << 8;
                        break;
                    case TriggerType.Key:
                        trigger1 |= 0x03 << 8;
                        break;
                    case TriggerType.Pickup:
                        trigger1 |= 0x04 << 8;
                        break;
                    case TriggerType.Heavy:
                        trigger1 |= 0x05 << 8;
                        break;
                    case TriggerType.Antipad:
                        trigger1 |= 0x06 << 8;
                        break;
                    case TriggerType.Combat:
                        trigger1 |= 0x07 << 8;
                        break;
                    case TriggerType.Dummy:
                        trigger1 |= 0x08 << 8;
                        break;
                    case TriggerType.Antitrigger:
                        trigger1 |= 0x09 << 8;
                        break;
                    case TriggerType.HeavySwitch:
                        trigger1 |= 0x0a << 8;
                        break;
                    case TriggerType.HeavyAntitrigger:
                        trigger1 |= 0x0b << 8;
                        break;
                    case TriggerType.Monkey:
                        trigger1 |= 0x0c << 8;
                        break;
                    case TriggerType.TightRope:
                        trigger1 |= 0x0d << 8;
                        break;
                    case TriggerType.Crawl:
                        trigger1 |= 0x0e << 8;
                        break;
                    case TriggerType.Climb:
                        trigger1 |= 0x0f << 8;
                        break;
                    case TriggerType.ConditionNg: // Not supported but still may be present in project
                    case TriggerType.Skeleton:
                        _progressReporter.ReportWarn("Sector (" + pos.X + ", " + pos.Y + ") in room " + room.Name + " uses trigger type which is not supported in Tomb Engine.");
                        break;
                    default:
                        throw new Exception("Unknown trigger type found '" + setupTrigger + "'");
                }

                // Do some warnings in case user switches targets and some incompatible trigger targets are left behind

                if (setupTrigger.TargetType == TriggerTargetType.ActionNg ||
                    setupTrigger.TargetType == TriggerTargetType.ParameterNg ||
                    setupTrigger.TargetType == TriggerTargetType.TimerfieldNg ||
                    setupTrigger.TargetType == TriggerTargetType.FmvNg)
                    _progressReporter.ReportWarn("Sector (" + pos.X + ", " + pos.Y + ") in room " + room.Name + " uses trigger target which is not supported in Tomb Engine.");

                var triggerSetup = TriggerParameters.Encode(setupTrigger.Timer, setupTrigger, _fdTimerMask);

                triggerSetup |= (ushort)(setupTrigger.OneShot ? 0x100 : 0);

                // Write bitmask
                triggerSetup |= (ushort)((setupTrigger.CodeBits & 0x1F) << 9);

                result.Add(trigger1);
                result.Add(triggerSetup);

                int writtenTriggers = 0;

                foreach (var trigger in triggers)
                {
                    ushort trigger2 = 0;

                    ushort func = (ushort)((ushort)trigger.TargetType << 10);

                    switch (trigger.TargetType)
                    {
                        case TriggerTargetType.Object:
                        case TriggerTargetType.Sink:
                        case TriggerTargetType.FlipMap:
                        case TriggerTargetType.FlipOn:
                        case TriggerTargetType.FlipOff:
                        case TriggerTargetType.Target:
                        case TriggerTargetType.FinishLevel:
                        case TriggerTargetType.PlayAudio:
                        case TriggerTargetType.FlipEffect:
                        case TriggerTargetType.Secret:
                            trigger2 = (ushort)(TriggerParameters.Encode(trigger.Target, trigger, _fdFunctionMask) | func);
                            result.Add(trigger2);
                            break;

                        case TriggerTargetType.Camera:
                            // Trigger for camera
                            trigger2 = (ushort)(TriggerParameters.Encode(trigger.Target, trigger, _fdFunctionMask) | func);
                            result.Add(trigger2);

                            // Additional short
                            trigger2 = TriggerParameters.Encode(trigger.Timer, trigger, _fdTimerMask);
                            trigger2 |= (ushort)(trigger.OneShot ? _fdOneShotBit : 0);
                            result.Add(trigger2);
                            break;

                        case TriggerTargetType.FlyByCamera:
                            // Trigger for fly by
                            if (!(trigger.Target is FlybyCameraInstance))
                                throw new Exception("A Flyby trigger must point to a flyby camera! ('" + trigger + "')");

                            var flyByCamera = (FlybyCameraInstance)trigger.Target;
                            trigger2 = (ushort)(flyByCamera.Sequence & _fdFunctionMask | func);
                            result.Add(trigger2);

                            trigger2 = (ushort)(trigger.OneShot ? _fdOneShotBit : 0);
                            result.Add(trigger2);
                            break;

                        case TriggerTargetType.VolumeEvent:
                        case TriggerTargetType.GlobalEvent:
                            if (!(trigger.Target is TriggerParameterString))
                            {
                                throw new Exception("An event trigger must reference an event set name! ('" + trigger + "')");
                            }

                            string setName = (trigger.Target as TriggerParameterString).Value;
                            {
                                int setIndex = TriggerEventSets.IndexOf(_level.Settings, trigger);

                                if (setIndex < 0)
                                {
                                    _progressReporter.ReportWarn("The trigger at (" + pos.X + ", " + pos.Y + ") in room " + room.Name + " refers to the missing event set '" + setName + "'.");
                                    continue;
                                }

                                trigger2 = (ushort)(setIndex & _fdFunctionMask | func);
                                result.Add(trigger2);

                                trigger2 = TriggerParameters.Encode(trigger.Timer, trigger, _fdTimerMask);
                                trigger2 |= (ushort)(trigger.OneShot ? _fdOneShotBit : 0);
                                result.Add(trigger2);
                            }

                            break;

                        default:
                            throw new Exception("Unknown trigger target found '" + trigger + "'");
                    }

                    writtenTriggers++;
                }

                // The engine reads actions until one has the end mark. When every action was left out, the mark has no place and the engine
                // would run the triggers of the next sector, so the sector gets no trigger. The word of a key, switch or pickup is no action.

                if (writtenTriggers == 0)
                    return new List<ushort>();

                bool waitsForObject = setupTrigger.TriggerType is TriggerType.Key or TriggerType.Switch or TriggerType.Pickup;

                if (waitsForObject && writtenTriggers == 1)
                {
                    SectorTriggers.ReportNoActions(room, pos, _progressReporter);
                    return new List<ushort>();
                }

                result[result.Count - 1] |= _fdEndBit; // End of the action list
            }

            return result;
        }

        // The numbers of the trigger parameters, made on first use: the floor data is built after the item and camera tables.
        private TriggerParameterEncoder _triggerParameters;

        private TriggerParameterEncoder TriggerParameters => _triggerParameters ??= new TriggerParameterEncoder
        {
            GameVersion = _level.Settings.GameVersion,
            Rooms = _roomRemapping,
            Moveables = _moveablesTable,
            AiObjects = _aiObjectsTable,
            Cameras = _cameraTables,
            ScriptIds = _scriptingIdsTable,
            Reporter = _progressReporter
        };

        private void BuildFloorDataCollision(RoomSectorShape shape, bool isCeiling, Room reportRoom, VectorInt2 reportPos)
        {
            TombEngineRoom newRoom = _tempRooms[reportRoom];
            TombEngineRoomSector newSector = newRoom.Sectors[newRoom.NumZSectors * reportPos.X + reportPos.Y];
            Sector sector = reportRoom.GetSector(reportPos);
            var newCollision = isCeiling ? newSector.CeilingCollision : newSector.FloorCollision;
            var portal = isCeiling ? sector.CeilingPortal : sector.FloorPortal;

            if (!shape.HasPortal)
                portal = null;

            if (shape.DescribeReplacedDiagonal(isCeiling, reportRoom, reportPos) is string replaced)
                _progressReporter.ReportWarn(replaced);

            if (!isCeiling && shape.HalvesCrossInTheMiddle && _level.Settings.Engine.Sectors.MissesStepsThatCrossInTheMiddle)
            {
                _progressReporter.ReportWarn(shape.DescribeStep(isCeiling, reportRoom, reportPos) + " has two halves that cross exactly in the middle of the sector. The heights are right, but the engine compares the halves only there, so it can miss the step: Lara is turned as by a straight wall when she runs along it, and an electric cleaner or a squishy block can drive onto it.");
            }

            if (shape.IsSplit)
            {
                if (shape.SplitDirectionIsXEqualsZ)
                {
                    newCollision.SplitAngle = (float)(Math.PI / 4);

                    if (shape.SplitWallFirst)
                    {
                        if (portal != null)
                            newCollision.Portals[0] = _roomRemapping[portal.AdjoiningRoom];

                        newCollision.Planes[0].Z = -float.MaxValue;
                    }
                    else
                    {
                        if (shape.SplitPortalFirst)
                            newCollision.Portals[0] = _roomRemapping[portal.AdjoiningRoom];

                        newCollision.Planes[0] = shape.GetSplitPlane(true, reportRoom.Position.Y);
                    }

                    if (shape.SplitWallSecond)
                    {
                        if (portal != null)
                            newCollision.Portals[1] = _roomRemapping[portal.AdjoiningRoom];

                        newCollision.Planes[1].Z = -float.MaxValue;
                    }
                    else
                    {
                        if (shape.SplitPortalSecond)
                            newCollision.Portals[1] = _roomRemapping[portal.AdjoiningRoom];

                        newCollision.Planes[1] = shape.GetSplitPlane(false, reportRoom.Position.Y);
                    }
                }
                else
                {
                    newCollision.SplitAngle = (float)(3 * Math.PI / 4);

                    if (shape.SplitWallSecond)
                    {
                        if (portal != null)
                            newCollision.Portals[0] = _roomRemapping[portal.AdjoiningRoom];

                        newCollision.Planes[0].Z = -float.MaxValue;
                    }
                    else
                    {
                        if (shape.SplitPortalSecond)
                            newCollision.Portals[0] = _roomRemapping[portal.AdjoiningRoom];

                        newCollision.Planes[0] = shape.GetSplitPlane(true, reportRoom.Position.Y);
                    }
                    if (shape.SplitWallFirst)
                    {
                        if (portal != null)
                            newCollision.Portals[1] = _roomRemapping[portal.AdjoiningRoom];

                        newCollision.Planes[1].Z = -float.MaxValue;
                    }
                    else
                    {
                        if (shape.SplitPortalFirst)
                            newCollision.Portals[1] = _roomRemapping[portal.AdjoiningRoom];

                        newCollision.Planes[1] = shape.GetSplitPlane(false, reportRoom.Position.Y);
                    }
                }
            }
            else
            {
                if (shape.SplitPortalFirst && shape.SplitPortalSecond)
                {
                    newCollision.Portals[0] = _roomRemapping[portal.AdjoiningRoom];
                    newCollision.Portals[1] = newCollision.Portals[0];
                }

                newCollision.Planes[0] = shape.GetPlane(reportRoom.Position.Y);
                newCollision.Planes[1] = newCollision.Planes[0];
            }
        }
    }
}
