#nullable enable

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombLib.LevelData.Compilers.Collision;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Compilers.RoomMeshes;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Engines;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers
{
    public sealed partial class LevelCompilerClassicTR
    {
        private readonly Dictionary<Room, int> _roomRemapping = new Dictionary<Room, int>(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<tr_room_portal, PortalInstance> _portalRemapping = new Dictionary<tr_room_portal, PortalInstance>();
        private readonly List<Room> _roomUnmapping = new List<Room>();

        // How the vertices of the added faces of a room get their light at the portals, for the rooms that have some.
        private readonly Dictionary<tr_room, AddedVertexLight<tr_room_vertex>> _addedLights = [];

        private int _unknownFootstepSectors;
        private Room _firstUnknownFootstepRoom;

        private void BuildRooms()
        {
            ReportProgress(5, "Lighting Rooms");
            Parallel.ForEach<Room>(_sortedRooms.Where(r => r != null), (room) => {
                room.RebuildLighting(!_level.Settings.FastMode);
            });

            ReportProgress(15, "Building rooms");

            foreach (var room in _sortedRooms.Where(r => r != null))
            {
                _roomRemapping.Add(room, _roomUnmapping.Count);
                _roomUnmapping.Add(room);
            }

            if (_fileEngine.OwnLimits.TryGetValue(Limit.RoomMaxCount, out int maxRooms))
            {
                if (_roomUnmapping.Count > maxRooms)
                    _progressReporter.ReportWarn("Level has " + _roomUnmapping.Count + " rooms, but " + _fileEngine.Name + " has room for " + maxRooms + ". The game may crash, above all when it is saved.");

                var highRooms = _sortedRooms.Skip(maxRooms).Where(r => r != null).ToList();

                if (highRooms.Count > 0)
                    _progressReporter.ReportWarn("Level has " + highRooms.Count + " rooms in slots above " + (maxRooms - 1) + ", the first of them is '" + highRooms[0] + "'. A script that names such a room, or a trigger or a script that names a static mesh in it, may find another one.");
            }

            ReportFlipMaps();

            _staticsTable = new Dictionary<StaticInstance, int>(ReferenceEqualityComparer.Instance);

            foreach (var room in _roomRemapping.Keys)
                _tempRooms.Add(room, BuildRoom(room));

            if (_unknownFootstepSectors > 0)
                _progressReporter.ReportWarn(_unknownFootstepSectors + " sectors have a footstep sound that " + _level.Settings.Engine.Name + " does not have, the first of them in room '" + _firstUnknownFootstepRoom + "'. The game plays another sound there. Give their textures a sound that the Texture sounds window offers.");

            // Remove WaterScheme values for water rooms
            Parallel.ForEach(_tempRooms.Values, (tr_room trRoom) => { if ((trRoom.Flags & 0x0001) != 0) trRoom.WaterScheme = 0; });

#if DEBUG
            using (var writer = new StreamWriter(File.OpenWrite("Portals.txt")))
            {
                for (int r = 0; r < _tempRooms.Count; r++)
                {
                    var newRoom = _tempRooms.ElementAt(r).Value;

                    writer.WriteLine("---------------------------------------");
                    writer.WriteLine("Room #" + r);
                    writer.WriteLine("---------------------------------------");

                    for (int p = 0; p < newRoom.Portals.Count; p++)
                    {
                        var portal = newRoom.Portals[p];
                        writer.WriteLine("\tPortal #" + p);
                        writer.WriteLine("\t--------------------");
                        writer.WriteLine("\tTo: Room #" + portal.AdjoiningRoom);
                        writer.WriteLine("\tNormal: <" + portal.Normal.X + ", " +
                                                         portal.Normal.Y + ", " +
                                                         portal.Normal.Z + ">");

                        for (int v = 0; v < portal.Vertices.Length; v++)
                        {
                            writer.WriteLine("\t\tVertex: " + v + " <" + portal.Vertices[v].X + ", " +
                                                                         portal.Vertices[v].Y + ", " +
                                                                         portal.Vertices[v].Z + ">");
                        }
                    }
                }
            }
#endif

            ReportProgress(20, "    Number of rooms: " + _roomUnmapping.Count);

            if (!_level.Settings.FastMode)
            {
                ReportProgress(23, "    Matching vertex colors on portals...");
                MatchPortalShades();
            }

            ReportProgress(25, "    Vertex colors on portals matched.");
        }

        private void MatchPortalShades()
        {
            var rules = ClassicShadeColorRules.For(_level.Settings);
            List<tr_room> rooms = _tempRooms.Values.ToList();
            List<ShadeMatchRoom<uint>> shadeRooms = rooms.Select(room => ShadeMatchRoomOf(room, rules)).ToList();

            var matcher = new PortalShadeMatcher<uint>(rules);
            matcher.Match(shadeRooms);

            Parallel.For(0, rooms.Count, r =>
            {
                List<tr_room_vertex> vertices = rooms[r].Vertices;
                ShadeMatchRoom<uint> shadeRoom = shadeRooms[r];

                for (int i = 0; i < vertices.Count; i++)
                {
                    if (!shadeRoom.OnPortal[i])
                        continue;

                    tr_room_vertex vertex = vertices[i];
                    vertex.IsOnPortal = true;

                    if (matcher.TryGetColor(shadeRoom, i, out uint color))
                        vertex = rules.Write(vertex, color);

                    vertices[i] = vertex;
                }

                foreach (PortalLightFollower follower in _addedLights.GetValueOrDefault(rooms[r])?.Followers ?? [])
                {
                    if (matcher.TryGetColor(shadeRoom, follower, out uint color))
                        vertices[follower.Vertex] = rules.Write(vertices[follower.Vertex], color);
                }
            });
        }

        private ShadeMatchRoom<uint> ShadeMatchRoomOf(tr_room room, ClassicShadeColorRules rules)
        {
            AddedVertexLight<tr_room_vertex>? addedLight = _addedLights.GetValueOrDefault(room);
            IReadOnlyList<tr_room_vertex> vertices = addedLight is null ? room.Vertices : [.. room.Vertices, .. addedLight.MissingEnds];

            return new ShadeMatchRoom<uint>
            {
                InterpolationMode = room.OriginalRoom.Properties.LightInterpolationMode,
                IsWater = (room.Flags & 1) == 1,
                AlternateKind = room.AlternateKind,
                AlternateGroup = room.AlternateGroup,
                AlternateRoom = room.AlternateRoom,
                X = room.Info.X,
                Z = room.Info.Z,
                Portals = [.. room.Portals.Select(portal => new ShadeMatchPortal(portal.AdjoiningRoom,
                    [.. portal.Vertices.Select(corner => new VectorInt3(corner.X, corner.Y, corner.Z))],
                    _portalRemapping.TryGetValue(portal, out PortalInstance? instance) ? instance.Opacity : null))],
                Positions = [.. vertices.Select(vertex => new Vector3(vertex.Position.X, vertex.Position.Y, vertex.Position.Z))],
                Colors = [.. vertices.Select(rules.Read)],
                UnmatchedVertices = addedLight?.UnmatchedVertices ?? FrozenSet<int>.Empty
            };
        }

        private tr_room BuildRoom(Room room)
        {
            WarnOfRoomSize(room);

            tr_room newRoom = CreateRoom(room);
            SetRoomFlags(room, newRoom);
            SetRoomType(room, newRoom);

            RoomLighting lighting = RoomLighting.Of(room, room.Portals, waterGlows: !_fileEngine.Rooms.GlowsWaterItself);
            SetLightEffect(lighting, newRoom);

            ClassicRoomMesh mesh = BuildMesh(room);
            WarnOfFaceCount(room, mesh);

            ClassicVertexEffects.Assign(room, lighting, _format, mesh.Vertices);
            newRoom.Sprites = ConvertSprites(room, mesh.Vertices);
            WarnOfVertexCount(room, mesh);

            newRoom.Vertices = mesh.Vertices;
            newRoom.Quads = mesh.Quads;
            newRoom.Triangles = mesh.Triangles;

            ConvertPortals(room, newRoom);
            ConvertSectors(room, newRoom);
            ConvertStatics(room, newRoom);
            ConvertLights(room, newRoom);
            AddVertexForLights(room, newRoom);

            if (mesh.CreateAddedLight() is { } addedLight)
                _addedLights.Add(newRoom, addedLight);

            return newRoom;
        }

        private void WarnOfRoomSize(Room room)
        {
            int maxDimensions = _limits[Limit.RoomDimensions];

            if (room.NumXSectors > maxDimensions || room.NumZSectors > maxDimensions)
            {
                _progressReporter.ReportWarn("Room '" + room + "' has " + room.NumXSectors + " by " + room.NumZSectors + " sectors, but " + _level.Settings.Engine.Name + " has room for " + maxDimensions +
                    " on a side, the border walls included. In the game its far walls turn up on the wrong side of the room. Make the room smaller or split it.");
            }
        }

        private tr_room CreateRoom(Room room) => new()
        {
            OriginalRoom = room,
            Lights = new List<tr4_room_light>(),
            StaticMeshes = new List<tr_room_staticmesh>(),
            Portals = new List<tr_room_portal>(),
            Info = CompiledRoomHeader.InfoOf(room),
            NumXSectors = checked((ushort)room.NumXSectors),
            NumZSectors = checked((ushort)room.NumZSectors),
            AlternateRoom = room.Alternated && room.AlternateRoom != null ? (short)_roomRemapping[room.AlternateRoom] : (short)-1,
            AlternateGroup = (byte)(room.Alternated ? room.AlternateGroup : 0),
            Flipped = room.Alternated,
            FlippedRoom = room.AlternateRoom,
            BaseRoom = room.AlternateBaseRoom,
            AlternateKind = CompiledRoomHeader.AlternateKindOf(room),
            ReverbInfo = room.Properties.Reverberation,
            AmbientIntensity = AmbientIntensityOf(room.Properties.AmbientLight),
            Flags = 0x40
        };

        private uint AmbientIntensityOf(Vector3 ambientLight)
        {
            if (_format.HasGrayRoomLight)
                return PackColorTo13BitGrayscale(ambientLight);

            tr_color color = PackColorTo24Bit(ambientLight);
            return ((uint)color.Red << 16) | ((uint)color.Green << 8) | color.Blue;
        }

        private void SetRoomFlags(Room room, tr_room newRoom)
        {
            RoomRules roomRules = _fileEngine.Rooms;

            if (room.Properties.FlagHorizon)
                newRoom.Flags |= 0x0008;

            if (room.Properties.FlagOutside)
                newRoom.Flags |= 0x0020;

            if (roomRules.HasDamage && room.Properties.FlagDamage)
                newRoom.Flags |= 0x0010;

            if (roomRules.HasCold && room.Properties.FlagCold)
                newRoom.Flags |= 0x1000;

            if (roomRules.HasLensFlareSwitch && room.Properties.FlagNoLensflare)
                newRoom.Flags |= 0x0080;
        }

        private void SetRoomType(Room room, tr_room newRoom)
        {
            RoomType type = room.Properties.Type;

            switch (type)
            {
                case RoomType.Water:
                    newRoom.Flags |= 0x0001;
                    break;

                case RoomType.Quicksand:
                    // TRX has quicksand in games whose file format is the one of an engine without it.
                    if (_level.Settings.Engine.Rooms.Types.Contains(type))
                        newRoom.Flags |= _format.QuicksandRoomFlag;
                    else
                        _progressReporter.ReportWarn("Room '" + room + "' is a quicksand room, but " + _level.Settings.Engine.Name + " has no quicksand. Lara moves in it as in a dry room. Choose another room type.");

                    break;

                case RoomType.Rain:
                    if (_fileEngine.Rooms.Types.Contains(type))
                        newRoom.Flags |= 0x0800;

                    break;

                case RoomType.Snow:
                    if (_fileEngine.Rooms.Types.Contains(type))
                        newRoom.Flags |= 0x0400;

                    break;
            }
        }

        private static void SetLightEffect(RoomLighting lighting, tr_room newRoom)
        {
            newRoom.WaterScheme = lighting.WaterScheme;

            // Only TR2 reads the light mode.
            switch (lighting.Effect)
            {
                case RoomLightEffect.GlowAndMovement:
                    newRoom.LightMode = 3;
                    newRoom.Flags |= 0x0100;
                    break;

                case RoomLightEffect.Movement:
                    newRoom.LightMode = 1;
                    break;

                case RoomLightEffect.Glow:
                case RoomLightEffect.Mist:
                    newRoom.LightMode = 2;
                    newRoom.Flags |= 0x0100;
                    break;

                case RoomLightEffect.Reflection:
                    newRoom.LightMode = 2;
                    newRoom.Flags |= 0x0200;
                    break;
            }
        }

        private ClassicRoomMesh BuildMesh(Room room)
        {
            var mesh = new ClassicRoomMesh(room, _textureInfoManager, _progressReporter);
            mesh.AddOwnFaces();

            if (!_level.Settings.FastMode)
                mesh.AddMergedStatics();

            mesh.AddImportedGeometry();
            mesh.AddAddedFaces(laterVertices: _fileEngine.Objects.HasRoomSprites ? room.Objects.OfType<SpriteInstance>().Count() : 0);
            return mesh;
        }

        private void WarnOfFaceCount(Room room, ClassicRoomMesh mesh)
        {
            int maxFaceCount = _limits[Limit.RoomFaceCount];
            int faceCount = mesh.Quads.Count + mesh.Triangles.Count;

            if (faceCount > maxFaceCount)
                _progressReporter.ReportWarn("Room '" + room.Name + "' has " + faceCount + " polygons, while limit is around " + maxFaceCount + ". Try to unmerge statics or remove some imported geometry objects." + NoteOfAddedFaces(room));
        }

        private static string NoteOfAddedFaces(Room room)
            => room.Added?.Faces.Count is > 0 and int count ? " Extensions added " + count + " faces to it." : string.Empty;

        // Converts the sprites of a room and adds a vertex for each of them.
        private List<tr_room_sprite> ConvertSprites(Room room, List<tr_room_vertex> vertices)
        {
            var sprites = new List<tr_room_sprite>();

            if (!_fileEngine.Objects.HasRoomSprites)
                return sprites;

            foreach (SpriteInstance sprite in room.Objects.OfType<SpriteInstance>())
            {
                if (!sprite.SpriteIsValid)
                {
                    _progressReporter.ReportWarn(sprite.ToShortString() + " is not present in any of wads and won't be included.");
                    continue;
                }

                sprites.Add(new tr_room_sprite { SpriteID = sprite.SpriteID, Vertex = vertices.Count });

                // Where the game tints with the color, it has the same order as that of the other vertices.
                Vector3 tint = _fileEngine.Objects.RoomSpriteTint == RoomSpriteTint.Color ? sprite.Color : new Vector3(sprite.Color.Z, sprite.Color.Y, sprite.Color.X);
                (ushort lighting1, ushort lighting2) = PackLightColor(tint, _level.Settings);

                vertices.Add(new tr_room_vertex
                {
                    Position = new tr_vertex((short)sprite.Position.X, (short)-(room.WorldPos.Y + sprite.Position.Y), (short)sprite.Position.Z),
                    Lighting1 = lighting1,
                    Lighting2 = lighting2
                });
            }

            return sprites;
        }

        // The sprites have vertices too, so they must be added before.
        private void WarnOfVertexCount(Room room, ClassicRoomMesh mesh)
        {
            int maxVertexCount = _limits[Limit.RoomVertexCount];

            if (mesh.Vertices.Count <= maxVertexCount)
                return;

            string moreVertices = _level.Settings.Engine.Rooms.MoreRoomVerticesNote is string note ? " " + note : string.Empty;

            _progressReporter.ReportWarn("Room '" + room.Name + "' has " + mesh.Vertices.Count + " vertices, but " + _level.Settings.Engine.Name + " has room for " + maxVertexCount +
                ". The game may crash or show wrong faces when Lara sees this room. Split the room, or put fewer imported geometry objects, merged static meshes and sprites into it." + NoteOfAddedFaces(room) + moreVertices);
        }

        private void ConvertStatics(Room room, tr_room newRoom)
        {
            foreach (StaticInstance instance in room.Objects.OfType<StaticInstance>())
            {
                // For the chunk of the static meshes of TRNG.
                _staticsTable.Add(instance, newRoom.StaticMeshes.Count);

                ushort intensity = PackLightColor(new Vector3(instance.Color.Z, instance.Color.Y, instance.Color.X), _level.Settings).Item2;

                newRoom.StaticMeshes.Add(new tr_room_staticmesh
                {
                    X = (int)Math.Round(newRoom.Info.X + instance.Position.X),
                    Y = (int)-Math.Round(room.WorldPos.Y + instance.Position.Y),
                    Z = (int)Math.Round(newRoom.Info.Z + instance.Position.Z),
                    Rotation = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, Math.Round(instance.RotationY * (65536.0 / 360.0)))),
                    ObjectID = checked((ushort)instance.WadObjectId.TypeId),
                    Intensity1 = intensity,
                    Intensity2 = _format.SecondStaticMeshLight(instance, intensity)
                });
            }
        }

        // TR4 skips the lights of a room without vertices, for example one whose faces are all invisible. One vertex that no face uses keeps them.
        // It lies in the middle of a sector, where it meets no vertex of another room.
        private void AddVertexForLights(Room room, tr_room newRoom)
        {
            if (newRoom.Vertices.Count > 0 || newRoom.Lights.Count == 0)
                return;

            const short MiddleOfSector = (short)(Level.SectorSizeUnit * 1.5f);
            (ushort lighting1, ushort lighting2) = PackLightColor(room.Properties.AmbientLight, _level.Settings);

            newRoom.Vertices.Add(new tr_room_vertex
            {
                Position = new tr_vertex(MiddleOfSector, (short)-room.WorldPos.Y, MiddleOfSector),
                Lighting1 = lighting1,
                Lighting2 = lighting2
            });
        }

        private void ConvertLights(Room room, tr_room newRoom)
        {
            int lightCount = 0;

            foreach (var light in room.Objects.OfType<LightInstance>())
            {
                // No engine gets an effect light, and the first engines light their moveables by fewer types.
                if (light.Type == LightType.Effect || light.Type is LightType.Spot or LightType.Shadow or LightType.FogBulb or LightType.Sun && !_fileEngine.Lights.LightsMoveables(light.Type))
                    continue;

                if (!light.Enabled || !light.IsDynamicallyUsed)
                    continue;

                tr_color color;
                ushort intensity;

                if (light.Type == LightType.FogBulb)
                {
                    if (!_fileEngine.Lights.HasFogBulbColor)
                    {
                        // HACK: remap TR4 fog bulb intensity to color (native TR4 hack)
                        var remappedColor = new Vector3(MathC.Clamp(light.Intensity, 0.0f, 2.0f));
                        color = PackColorTo24Bit(remappedColor);
                    }
                    else
                    {
                        // TR5 stores fog bulb intensity and color separately as real values
                        color = PackColorTo24Bit(light.Color);
                    }

                    intensity = (ushort)8191;
                }
                else
                {
                    color = PackColorTo24Bit(light.Color);
                    intensity = (ushort)Math.Min(_fileEngine.Lights.MaxFileIntensity.Value, Math.Abs(light.Intensity) * LightRules.FileIntensityOfOne);
                }

                if (intensity == 0 || color.Red == 0 && color.Green == 0 && color.Blue == 0)
                    continue;
                lightCount += 1;

                var newLight = new tr4_room_light
                {
                    X = (int)Math.Round(newRoom.Info.X + light.Position.X),
                    Y = (int)-Math.Round(light.Position.Y + room.WorldPos.Y),
                    Z = (int)Math.Round(newRoom.Info.Z + light.Position.Z),
                    Color = color,
                    Intensity = intensity
                };

                switch (light.Type)
                {
                    case LightType.Point:
                        newLight.LightType = 1;
                        newLight.In  = light.InnerRange * Level.SectorSizeUnit;
                        newLight.Out = light.OuterRange * Level.SectorSizeUnit;
                        break;
                    case LightType.Shadow:
                        newLight.LightType = 3;
                        newLight.In  = light.InnerRange * Level.SectorSizeUnit;
                        newLight.Out = light.OuterRange * Level.SectorSizeUnit;
                        break;
                    case LightType.Spot:
                        newLight.LightType = 2;
                        newLight.In = (float)Math.Cos(light.InnerAngle * (Math.PI / 180));
                        newLight.Out = (float)Math.Cos(light.OuterAngle * (Math.PI / 180));
                        newLight.Length = light.InnerRange * Level.SectorSizeUnit;
                        newLight.CutOff = light.OuterRange * Level.SectorSizeUnit;
                        Vector3 spotDirection = light.GetDirection();
                        newLight.DirectionX = -spotDirection.X;
                        newLight.DirectionY =  spotDirection.Y;
                        newLight.DirectionZ = -spotDirection.Z;
                        break;
                    case LightType.Sun:
                        newLight.LightType = 0;
                        newLight.In = 0;
                        newLight.Out = 0;
                        newLight.Length = 0;
                        newLight.CutOff = 0;
                        Vector3 sunDirection = light.GetDirection();
                        newLight.DirectionX = -sunDirection.X;
                        newLight.DirectionY =  sunDirection.Y;
                        newLight.DirectionZ = -sunDirection.Z;
                        break;
                    case LightType.FogBulb:
                        // The lights keep the order of the level, with the fog bulbs among them. After a fog bulb, TR4 reads the intensity of each other light from an
                        // entry further up (docs/open-work.md). It stays like this on purpose: the fog bulbs last would change the light on the objects of a level that is
                        // compiled again.
                        newLight.LightType = 4;
                        newLight.In  = light.InnerRange * Level.SectorSizeUnit;
                        newLight.Out = light.OuterRange * Level.SectorSizeUnit;
                        newLight.Length = light.Intensity; // Store float intensity as length
                        break;
                    default:
                        throw new Exception("Unknown light type '" + light.Type + "' encountered.");
                }

                newRoom.Lights.Add(newLight);
            }

            int lightLimit = _limits[Limit.RoomLightCount];
            if (lightCount > lightLimit)
                _progressReporter.ReportWarn("Room '" + room + "' has more than " + lightLimit + " dynamic lights (count is " + lightCount + "). This may cause crashes.");
        }

        private void ReportFlipMaps()
        {
            if (_level.Settings.Engine.Triggers.MaxFlipMap is not { } maxFlipMap)
                return;

            if (_level.Settings.Engine.Rooms.MaxFlipGroup(_level.Settings) == 0)
            {
                int flipMaps = _roomUnmapping.Where(room => room.AlternateRoom != null).Select(room => room.AlternateGroup).Distinct().Count();

                if (flipMaps > 1)
                    _progressReporter.ReportWarn("The rooms have " + flipMaps + " different flip maps, but " + _level.Settings.Engine.Name + " flips all rooms with a flip room together. Plan the level so that they can all flip at once.");

                return;
            }

            foreach (Room room in _roomUnmapping.Where(room => room.AlternateRoom != null && room.AlternateGroup > maxFlipMap))
                _progressReporter.ReportWarn("Room '" + room + "' has the flip map " + room.AlternateGroup + ", but " + _level.Settings.Engine.Name + " has room for 0 to " + maxFlipMap + " only. The trigger that flips it changes other data of the game. Give the room and its triggers a flip map from 0 to " + maxFlipMap + ".");
        }

        private void ConvertSectors(Room room, tr_room newRoom)
        {
            newRoom.Sectors = new tr_room_sector[room.NumXSectors * room.NumZSectors];

            for (var z = 0; z < room.NumZSectors; z++)
            {
                for (var x = 0; x < room.NumXSectors; x++)
                {
                    var sector = room.Sectors[x, z];
                    var compiledSector = new tr_room_sector();

                    if (_format.SharesBoxWithFootStepSound)
                    {
                        TextureFootStep.Type sound = SectorFootstep.Of(room, x, z);
                        compiledSector.BoxIndex = (ushort)(0x7ff0 | (0xf & (short)sound));

                        if (sound > _level.Settings.Engine.Textures.LastFootStepSound && !sector.IsAnyWall)
                        {
                            _unknownFootstepSectors++;
                            _firstUnknownFootstepRoom ??= room;
                        }
                    }
                    else
                        compiledSector.BoxIndex = 0xffff;
                    compiledSector.FloorDataIndex = 0;

                    // Setup portals
                    if (PortalConnections.OfFloor(room, new VectorInt2(x, z), true).TraversableType != RoomConnectionType.NoPortal)
                        compiledSector.RoomBelow = (byte)_roomRemapping[sector.FloorPortal.AdjoiningRoom];
                    else
                        compiledSector.RoomBelow = 255;

                    if (PortalConnections.OfCeiling(room, new VectorInt2(x, z), true).TraversableType != RoomConnectionType.NoPortal)
                        compiledSector.RoomAbove = (byte)_roomRemapping[sector.CeilingPortal.AdjoiningRoom];
                    else
                        compiledSector.RoomAbove = 255;

                    SectorSurface floor = sector.Floor.WorldToClicks();
                    SectorSurface ceiling = sector.Ceiling.WorldToClicks();

                    // Setup floor heights
                    if (x == 0 || z == 0 || x == room.NumXSectors - 1 || z == room.NumZSectors - 1 ||
                        sector.Type == SectorType.BorderWall || sector.Type == SectorType.Wall)
                    {
                        compiledSector.Floor = (sbyte)(-Clicks.FromWorld(room.Position.Y) - floor.Max);
                        compiledSector.Ceiling = (sbyte)(-Clicks.FromWorld(room.Position.Y) - ceiling.Min);
                        if (compiledSector.Floor < compiledSector.Ceiling) compiledSector.Floor = compiledSector.Ceiling;
                    }
                    else
                    {
                        compiledSector.Floor = (sbyte)(-Clicks.FromWorld(room.Position.Y) - floor.Max);
                        compiledSector.Ceiling = (sbyte)(-Clicks.FromWorld(room.Position.Y) - ceiling.Min);
                    }

                    newRoom.Sectors[room.NumZSectors * x + z] = compiledSector;
                }
            }
        }

        private void ConvertPortals(Room room, tr_room newRoom)
        {
            foreach ((PortalInstance portal, tr_vertex[] vertices, tr_vertex normal) in ClassicRoomPortals.Of(room))
            {
                var portalToAdd = new tr_room_portal
                {
                    AdjoiningRoom = (ushort)_roomRemapping[portal.AdjoiningRoom],
                    Vertices = vertices,
                    Normal = normal
                };

                _portalRemapping.TryAdd(portalToAdd, portal);
                newRoom.Portals.Add(portalToAdd);
            }
        }

        internal static Tuple<ushort, ushort> PackLightColor(Vector3 color, LevelSettings settings)
        {
            ushort packed1 = 0;
            ushort packed2 = 0;

            if (settings.Room32BitLighting && settings.Engine.Options.IsUsed(LevelOption.Room32BitLighting))
            {
                packed1 = PackColorTo24BitLow(color);
                packed2 = PackColorTo24BitHigh(color);
            }
            else if (settings.Engine.Lights.HasColor)
            {
                packed1 = PackColorTo16Bit(color);
                packed2 = packed1;
            }
            else
            {
                packed1 = PackColorTo13BitGrayscale(color);
                packed2 = packed1;
            }

            return new Tuple<ushort, ushort>(packed1, packed2);
        }

        private static ushort PackColorTo16Bit(Vector3 color)
        {
            color *= 16.0f;
            color += new Vector3(0.5f); // Round correctly
            color = Vector3.Min(new Vector3(31), Vector3.Max(new Vector3(0), color));

            ushort tmp = 0;
            tmp |= (ushort)((ushort)color.X << 10);
            tmp |= (ushort)((ushort)color.Y << 5);
            tmp |= (ushort)color.Z;
            return tmp;
        }

        // Takes the average color value and packs it into an inversed 13 Bit luma value (Higher = Darker)
        // Used for TR1? and TR2 and TR3 for AmbientInensity
        private static ushort PackColorTo13BitGrayscale(Vector3 color)
        {
            // Normalize
            float avg = MathC.Clamp((color / 2.0f).GetLuma(), 0.0f, 1.0f);
            // Invert
            avg = 1.0f - avg;
            // Multiply by 255 to get 8 bits
            avg *= 255.0f;
            ushort value = (ushort)avg;
            // Bitshift to left for whatever reason
            value <<= 5;
            return value;
        }

        internal static uint PackColorTo32Bit(Vector3 color)
        {
            color *= 128.0f;
            color += new Vector3(0.5f); // Round correctly
            color = Vector3.Min(new Vector3(255), Vector3.Max(new Vector3(0), color));

            uint result = (uint)(0xff000000 + ((byte)color.X << 16) + ((byte)color.Y << 8) + (byte)color.Z);
            return result;
        }

        private static tr_color PackColorTo24Bit(Vector3 color)
        {
            color *= 128.0f;
            color += new Vector3(0.5f); // Round correctly
            color = Vector3.Min(new Vector3(255), Vector3.Max(new Vector3(0), color));

            tr_color result;
            result.Red = (byte)color.X;
            result.Green = (byte)color.Y;
            result.Blue = (byte)color.Z;
            return result;
        }

        private static ushort PackColorTo24BitHigh(Vector3 color)
        {
            tr_color result = PackColorTo24Bit(color);
            ushort high = 0;
            high |= (ushort)((result.Red >> 3) << 10);
            high |= (ushort)((result.Green >> 3) << 5);
            high |= (ushort)(result.Blue >> 3);
            return high;
        }

        private static ushort PackColorTo24BitLow(Vector3 color)
        {
            tr_color result = PackColorTo24Bit(color);
            ushort low = 0;
            low |= (ushort)((result.Red & 0x7) << 6);
            low |= (ushort)((result.Green & 0x7) << 3);
            low |= (ushort)(result.Blue & 0x7);
            return low;
        }
    }
}
