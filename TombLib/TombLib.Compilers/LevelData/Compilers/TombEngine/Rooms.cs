#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using TombLib.LevelData.Compilers.Collision;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers.TombEngine
{
    public sealed partial class LevelCompilerTombEngine
    {
        private static readonly PortalBuilder s_portalBuilder = new(TombEnginePortalRules.Instance);

        private readonly Dictionary<Room, int> _roomRemapping = new Dictionary<Room, int>(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<TombEnginePortal, PortalInstance> _portalRemapping = new Dictionary<TombEnginePortal, PortalInstance>();
        private readonly List<Room> _roomUnmapping = new List<Room>();
        private TombEngineRoomTextures _roomTextures;
        private readonly TombEngineRoomNormals _roomNormals = new TombEngineRoomNormals();

		private void BuildRooms(CancellationToken cancelToken)
        {
            ReportProgress(5, "Lighting Rooms");

            ParallelOptions parallelOptions = new ParallelOptions()
            {
                CancellationToken = cancelToken
            };

            Parallel.ForEach(_level.ExistingRooms, parallelOptions, (room) =>
            {
                room.RebuildLighting(!_level.Settings.FastMode);
            });

			ReportProgress(15, "Building rooms");

            foreach (var room in _level.ExistingRooms)
            {
                _roomRemapping.Add(room, _roomUnmapping.Count);
                _roomUnmapping.Add(room);
                room.RebuildPortalsCache();
            }

            _roomTextures = new TombEngineRoomTextures(_textureInfoManager, _materialNames, _level.Settings);

            foreach (var room in _roomRemapping.Keys)
            {
                cancelToken.ThrowIfCancellationRequested();
                _tempRooms.Add(room, BuildRoom(room));
            }

            // Remove WaterScheme values for water rooms
            Parallel.ForEach(_tempRooms.Values, parallelOptions, (TombEngineRoom trRoom) => { if ((trRoom.Flags & 0x0001) != 0) trRoom.WaterScheme = 0; });

            ReportProgress(20, "    Number of rooms: " + _roomUnmapping.Count);

            if (!_level.Settings.FastMode)
            {
                ReportProgress(23, "    Matching vertex colors on portals...");
                MatchPortalShades(parallelOptions);
            }

            ReportProgress(25, "    Vertex colors on portals matched.");
        }

        private void MatchPortalShades(ParallelOptions parallelOptions)
        {
            List<TombEngineRoom> rooms = _tempRooms.Values.ToList();
            List<ShadeMatchRoom<Vector3>> shadeRooms = rooms.Select(ShadeMatchRoomOf).ToList();

            var matcher = new PortalShadeMatcher<Vector3>(TombEngineShadeColorRules.Instance);
            matcher.Match(shadeRooms, parallelOptions.CancellationToken);

            Parallel.For(0, rooms.Count, parallelOptions, r =>
            {
                List<TombEngineVertex> vertices = rooms[r].Vertices;
                ShadeMatchRoom<Vector3> shadeRoom = shadeRooms[r];

                for (int i = 0; i < vertices.Count; i++)
                {
                    if (!shadeRoom.OnPortal[i])
                        continue;

                    TombEngineVertex vertex = vertices[i];
                    vertex.IsOnPortal = true;

                    if (matcher.TryGetColor(shadeRoom, i, out Vector3 color))
                        vertex.Color = color;

                    vertices[i] = vertex;
                }
            });
        }

        private ShadeMatchRoom<Vector3> ShadeMatchRoomOf(TombEngineRoom room) => new()
        {
            InterpolationMode = room.OriginalRoom.Properties.LightInterpolationMode,
            IsWater = (room.Flags & 1) == 1,
            AlternateKind = room.AlternateKind,
            AlternateGroup = room.AlternateGroup,
            AlternateRoom = room.AlternateRoom,
            X = room.Info.X,
            Z = room.Info.Z,
            Portals = [.. room.Portals.Select(portal => new ShadeMatchPortal(portal.AdjoiningRoom, portal.Vertices,
                _portalRemapping.TryGetValue(portal, out PortalInstance? instance) ? instance.Opacity : null))],
            Positions = [.. room.Vertices.Select(vertex => vertex.Position)],
            Colors = [.. room.Vertices.Select(vertex => vertex.Color)]
        };

        internal static Vector3 NormalizeColorRange(Vector3 color)
        {
            return color * 0.5f;
        }

        private TombEngineRoom BuildRoom(Room room)
        {
            WarnOfRoomSize(room);
            WarnOfRoomPosition(room);

            TombEngineRoom newRoom = CreateRoom(room);
            SetRoomFlags(room, newRoom);
            SetRoomType(room, newRoom);

            RoomLighting lighting = RoomLighting.Of(room, room.PortalsCache, waterGlows: true);
            SetLightEffect(lighting, newRoom);

            TombEngineRoomMesh mesh = BuildMesh(room);
            TombEngineVertexEffects.Assign(room, lighting, mesh.Vertices);

            newRoom.Vertices = mesh.Vertices;
            newRoom.Polygons = mesh.Polygons;

            ConvertPortals(room, PortalBuilder.PortalsInSectorOrder(room), newRoom);
            ConvertSectors(room, newRoom);
            ConvertStatics(room, newRoom);
            ConvertLights(room, newRoom);
            AddVertexForLights(room, newRoom);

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

        private void WarnOfRoomPosition(Room room)
        {
            if (room.Position.X <= -1 || room.Position.Z <= -1)
                _progressReporter.ReportWarn("Room '" + room + "' is out of map bounds. Collision and AI errors may occur. Move room back into the map if it's reachable.");
        }

        private TombEngineRoom CreateRoom(Room room) => new()
        {
            OriginalRoom = room,
            Lights = new List<TombEngineRoomLight>(),
            StaticMeshes = new List<TombEngineRoomStaticMesh>(),
            Portals = new List<TombEnginePortal>(),
            Info = CompiledRoomHeader.InfoOf(room),
            NumXSectors = checked((ushort)room.NumXSectors),
            NumZSectors = checked((ushort)room.NumZSectors),
            AlternateRoom = room.Alternated && room.AlternateRoom != null ? _roomRemapping[room.AlternateRoom] : -1,
            AlternateGroup = room.Alternated ? room.AlternateGroup : -1,
            Flipped = room.Alternated,
            FlippedRoom = room.AlternateRoom,
            BaseRoom = room.AlternateBaseRoom,
            AlternateKind = CompiledRoomHeader.AlternateKindOf(room),
            ReverbInfo = room.Properties.Reverberation,
            AmbientLight = NormalizeColorRange(room.Properties.AmbientLight),
            Flags = 0
        };

        private static void SetRoomFlags(Room room, TombEngineRoom newRoom)
        {
            RoomProperties properties = room.Properties;

            if (properties.FlagHorizon)
                newRoom.Flags |= 0x0008;

            if (properties.FlagOutside)
                newRoom.Flags |= 0x0020;

            // The room does not lie beside the horizon.
            if (!properties.FlagHorizon && !room.PortalsCache.Any(p => PortalNeighbors.RoomBehind(p).Properties.FlagHorizon))
                newRoom.Flags |= 0x0040;

            if (properties.FlagDamage)
                newRoom.Flags |= 0x0800;

            if (properties.FlagCold)
                newRoom.Flags |= 0x1000;

            if (properties.FlagNoLensflare)
                newRoom.Flags |= 0x0080;

            if (properties.FlagNoCaustics)
                newRoom.Flags |= 0x0200;
        }

        private static void SetRoomType(Room room, TombEngineRoom newRoom)
        {
            switch (room.Properties.Type)
            {
                case RoomType.Water:
                    newRoom.Flags |= 0x0001;
                    break;

                case RoomType.Quicksand:
                    newRoom.Flags |= 0x0004;
                    break;
            }
        }

        private static void SetLightEffect(RoomLighting lighting, TombEngineRoom newRoom)
        {
            newRoom.WaterScheme = lighting.WaterScheme;

            if (lighting.Effect is RoomLightEffect.GlowAndMovement or RoomLightEffect.Glow or RoomLightEffect.Mist)
                newRoom.Flags |= 0x0100;
        }

        private TombEngineRoomMesh BuildMesh(Room room)
        {
            var mesh = new TombEngineRoomMesh(room, _roomTextures, _progressReporter);
            mesh.AddOwnFaces();

            if (!_level.Settings.FastMode)
                mesh.AddMergedStatics();

            mesh.AddImportedGeometry(_roomNormals.SmoothedFaces);
            return mesh;
        }

        private void ConvertStatics(Room room, TombEngineRoom newRoom)
        {
            foreach (StaticInstance instance in room.Objects.OfType<StaticInstance>())
            {
                if (_level.Settings.WadTryGetStatic(instance.WadObjectId) is null)
                    continue;

                newRoom.StaticMeshes.Add(new TombEngineRoomStaticMesh
                {
                    X = (int)Math.Round(newRoom.Info.X + instance.Position.X),
                    Y = (int)-Math.Round(room.WorldPos.Y + instance.Position.Y),
                    Z = (int)Math.Round(newRoom.Info.Z + instance.Position.Z),
                    Yaw = ToTrAngle(instance.RotationY),
                    Scale = instance.Scale,
                    ObjectID = checked((ushort)instance.WadObjectId.TypeId),
                    Flags = 0x0007, // FIXME: later let user choose if solid (0x0007) or soft (0x0005)!
                    Color = new Vector4(NormalizeColorRange(instance.Color), 1.0f),
                    HitPoints = 0,
                    LuaName = instance.LuaName ?? string.Empty
                });
            }
        }

        // The engine skips the lights of a room without vertices, for example one whose faces are all invisible. One vertex that no face uses keeps them.
        // It lies in the middle of a sector, where it meets no vertex of another room.
        private static void AddVertexForLights(Room room, TombEngineRoom newRoom)
        {
            if (newRoom.Vertices.Count > 0 || newRoom.Lights.Count == 0)
                return;

            newRoom.Vertices.Add(new TombEngineVertex
            {
                Position = new Vector3(Level.SectorSizeUnit * 1.5f, -room.WorldPos.Y, Level.SectorSizeUnit * 1.5f),
                Color = newRoom.AmbientLight
            });
        }

        private void ConvertLights(Room room, TombEngineRoom newRoom)
        {
            int lightCount = 0;

            foreach (var light in room.Objects.OfType<LightInstance>())
            {
                if (!light.Enabled || !light.IsDynamicallyUsed)
                    continue;

                if (light.Intensity == 0 || light.Color.X == 0 && light.Color.Y == 0 && light.Color.Z == 0)
                    continue;

                lightCount += 1;

                var newLight = new TombEngineRoomLight
                {
                    Position = new VectorInt3(
                        (int)Math.Round(newRoom.Info.X + light.Position.X),
                        (int)-Math.Round(light.Position.Y + room.WorldPos.Y),
                        (int)Math.Round(newRoom.Info.Z + light.Position.Z)),
                    Color = NormalizeColorRange(light.Color),
                    Intensity = light.Intensity
                };

                switch (light.Type)
                {
                    case LightType.Point:
                        newLight.LightType = 1;
                        newLight.In  = light.InnerRange * Level.SectorSizeUnit;
                        newLight.Out = light.OuterRange * Level.SectorSizeUnit;
                        newLight.CastDynamicShadows = light.CastDynamicShadows;
                        break;
                    case LightType.Shadow:
                        newLight.LightType = 3;
                        newLight.In  = light.InnerRange * Level.SectorSizeUnit;
                        newLight.Out = light.OuterRange * Level.SectorSizeUnit;
                        break;
                    case LightType.Spot:
                        newLight.LightType = 2;
                        newLight.In = light.InnerAngle;
                        newLight.Out = light.OuterAngle;
                        newLight.Length = light.InnerRange * Level.SectorSizeUnit;
                        newLight.CutOff = light.OuterRange * Level.SectorSizeUnit;
                        Vector3 spotDirection = light.GetDirection();
                        newLight.Direction.X = spotDirection.X;
                        newLight.Direction.Y = -spotDirection.Y;
                        newLight.Direction.Z = spotDirection.Z;
                        newLight.CastDynamicShadows = light.CastDynamicShadows;
                        break;
                    case LightType.Sun:
                        newLight.LightType = 0;
                        newLight.In = 0;
                        newLight.Out = 0;
                        newLight.Length = 0;
                        newLight.CutOff = 0;
                        Vector3 sunDirection = light.GetDirection();
                        newLight.Direction.X = sunDirection.X;
                        newLight.Direction.Y = -sunDirection.Y;
                        newLight.Direction.Z = sunDirection.Z;
                        newLight.CastDynamicShadows = light.CastDynamicShadows;
                        break;
                    case LightType.FogBulb:
                        newLight.LightType = 4;
                        newLight.In  = light.InnerRange * Level.SectorSizeUnit;
                        newLight.Out = light.OuterRange * Level.SectorSizeUnit;
                        break;
                    case LightType.Effect:
                        continue;
                    default:
                        throw new Exception("Unknown light type '" + light.Type + "' encountered.");
                }

                newRoom.Lights.Add(newLight);
            }
        }

        private void ConvertSectors(Room room, TombEngineRoom newRoom)
        {
            newRoom.Sectors = new TombEngineRoomSector[room.NumXSectors * room.NumZSectors];

            for (var z = 0; z < room.NumZSectors; z++)
            {
                for (var x = 0; x < room.NumXSectors; x++)
                {
                    var sector = room.Sectors[x, z];
                    var compiledSector = new TombEngineRoomSector();

                    compiledSector.FloorCollision = new TombEngineCollisionInfo();
                    compiledSector.FloorCollision.Portals = new int[2] {-1, -1};
                    compiledSector.FloorCollision.Planes = new Vector3[2];
                    compiledSector.CeilingCollision = new TombEngineCollisionInfo();
                    compiledSector.CeilingCollision.Portals = new int[2] {-1, -1};
                    compiledSector.CeilingCollision.Planes = new Vector3[2];
                    compiledSector.WallPortal = -1;
                    compiledSector.StepSound = (int)SectorFootstep.Of(room, x, z);
                    compiledSector.BoxIndex = -1;
                    compiledSector.TriggerIndex = -1;

                    compiledSector.Flags = new TombEngineSectorFlags()
                    {
                        ClimbEast     = (sector.Flags & SectorFlags.ClimbPositiveX) != 0,
                        ClimbNorth    = (sector.Flags & SectorFlags.ClimbPositiveZ) != 0,
                        ClimbSouth    = (sector.Flags & SectorFlags.ClimbNegativeZ) != 0,
                        ClimbWest     = (sector.Flags & SectorFlags.ClimbNegativeX) != 0,
                        Death         = (sector.Flags & SectorFlags.DeathFire) != 0,
                        MarkBeetle    = (sector.Flags & SectorFlags.Beetle) != 0,
                        Monkeyswing   = (sector.Flags & SectorFlags.Monkey) != 0,
                        MarkTriggerer = (sector.Flags & SectorFlags.TriggerTriggerer) != 0
                    };

                    newRoom.Sectors[room.NumZSectors * x + z] = compiledSector;
                }
            }
        }

        private void ConvertPortals(Room room, IEnumerable<PortalInstance> portals, TombEngineRoom newRoom)
        {
            foreach (var portal in portals)
            {
                if (portal.Direction is PortalDirection.Floor or PortalDirection.Ceiling)
                    ConvertFloorCeilingPortal(room, portal, newRoom.Portals);
                else
                    ConvertWallPortal(room, portal, newRoom.Portals);
            }

            MergePortals(newRoom);
        }

        private void ConvertWallPortal(Room room, PortalInstance portal, List<TombEnginePortal> outPortals)
        {
            PortalQuad quad = PortalBuilder.WallQuad(room, portal);
            AddPortal(portal, quad, outPortals);

            if (portal.Effect == PortalEffectType.ClassicMirror)
                AddMirror(room, portal, quad);
        }

        private void AddPortal(PortalInstance portal, PortalQuad quad, List<TombEnginePortal> outPortals)
        {
            var portalToAdd = new TombEnginePortal
            {
                AdjoiningRoom = (ushort)_roomRemapping[portal.AdjoiningRoom],
                Vertices = quad.Vertices,
                Normal = quad.Normal,
                Direction = portal.Direction
            };

            _portalRemapping.TryAdd(portalToAdd, portal);
            outPortals.Add(portalToAdd);
        }

        // Joins the portals of the room to one adjoining room through one wall, the floor or the ceiling into one portal over the box that holds them
        // all. A joined floor or ceiling portal is level, at the lowest point of a floor and the highest point of a ceiling, so its normal points straight
        // up or down: TombEngine tests a portal for facing the camera with its normal and its first corner.
        private void MergePortals(TombEngineRoom room)
        {
            var mergedPortals = new List<TombEnginePortal>();

            foreach (TombEnginePortal portalToMerge in room.Portals)
            {
                int index = mergedPortals.FindIndex(merged => merged.AdjoiningRoom == portalToMerge.AdjoiningRoom && merged.Direction == portalToMerge.Direction);

                if (index < 0)
                {
                    mergedPortals.Add(portalToMerge);
                    continue;
                }

                TombEnginePortal mergedPortal = mergedPortals[index];

                int xMin = Math.Min(portalToMerge.Vertices.Min(v => v.X), mergedPortal.Vertices.Min(v => v.X));
                int yTop = Math.Min(portalToMerge.Vertices.Min(v => v.Y), mergedPortal.Vertices.Min(v => v.Y));
                int zMin = Math.Min(portalToMerge.Vertices.Min(v => v.Z), mergedPortal.Vertices.Min(v => v.Z));
                int xMax = Math.Max(portalToMerge.Vertices.Max(v => v.X), mergedPortal.Vertices.Max(v => v.X));
                int yBottom = Math.Max(portalToMerge.Vertices.Max(v => v.Y), mergedPortal.Vertices.Max(v => v.Y));
                int zMax = Math.Max(portalToMerge.Vertices.Max(v => v.Z), mergedPortal.Vertices.Max(v => v.Z));

                switch (portalToMerge.Direction)
                {
                    case PortalDirection.WallPositiveX:
                        mergedPortal.Vertices[0] = new VectorInt3(xMax, yTop, zMax);
                        mergedPortal.Vertices[1] = new VectorInt3(xMax, yTop, zMin);
                        mergedPortal.Vertices[2] = new VectorInt3(xMax, yBottom, zMin);
                        mergedPortal.Vertices[3] = new VectorInt3(xMax, yBottom, zMax);
                        break;

                    case PortalDirection.WallNegativeX:
                        mergedPortal.Vertices[0] = new VectorInt3(xMin, yTop, zMin);
                        mergedPortal.Vertices[1] = new VectorInt3(xMin, yTop, zMax);
                        mergedPortal.Vertices[2] = new VectorInt3(xMin, yBottom, zMax);
                        mergedPortal.Vertices[3] = new VectorInt3(xMin, yBottom, zMin);
                        break;

                    case PortalDirection.WallPositiveZ:
                        mergedPortal.Vertices[0] = new VectorInt3(xMin, yTop, zMax);
                        mergedPortal.Vertices[1] = new VectorInt3(xMax, yTop, zMax);
                        mergedPortal.Vertices[2] = new VectorInt3(xMax, yBottom, zMax);
                        mergedPortal.Vertices[3] = new VectorInt3(xMin, yBottom, zMax);
                        break;

                    case PortalDirection.WallNegativeZ:
                        mergedPortal.Vertices[0] = new VectorInt3(xMax, yTop, zMin);
                        mergedPortal.Vertices[1] = new VectorInt3(xMin, yTop, zMin);
                        mergedPortal.Vertices[2] = new VectorInt3(xMin, yBottom, zMin);
                        mergedPortal.Vertices[3] = new VectorInt3(xMax, yBottom, zMin);
                        break;

                    case PortalDirection.Floor:
                        mergedPortal.Vertices[0] = new VectorInt3(xMax, yBottom, zMax);
                        mergedPortal.Vertices[1] = new VectorInt3(xMin, yBottom, zMax);
                        mergedPortal.Vertices[2] = new VectorInt3(xMin, yBottom, zMin);
                        mergedPortal.Vertices[3] = new VectorInt3(xMax, yBottom, zMin);
                        SetNormal(ref mergedPortal, new VectorInt3(0, -1, 0));
                        break;

                    case PortalDirection.Ceiling:
                        mergedPortal.Vertices[0] = new VectorInt3(xMax, yTop, zMin);
                        mergedPortal.Vertices[1] = new VectorInt3(xMin, yTop, zMin);
                        mergedPortal.Vertices[2] = new VectorInt3(xMin, yTop, zMax);
                        mergedPortal.Vertices[3] = new VectorInt3(xMax, yTop, zMax);
                        SetNormal(ref mergedPortal, new VectorInt3(0, 1, 0));
                        break;
                }

                mergedPortals[index] = mergedPortal;
            }

            room.Portals = mergedPortals;
        }

        // Gives a compiled portal another normal and keeps the editor portal it stands for findable under it.
        private void SetNormal(ref TombEnginePortal portal, VectorInt3 normal)
        {
            if (portal.Normal == normal)
                return;

            _portalRemapping.TryGetValue(portal, out PortalInstance? instance);
            portal.Normal = normal;

            if (instance is not null)
                _portalRemapping.TryAdd(portal, instance);
        }

        private void ConvertFloorCeilingPortal(Room room, PortalInstance portal, List<TombEnginePortal> outPortals)
        {
            bool isCeiling = portal.Direction == PortalDirection.Ceiling;
            List<PortalPlaneArea> planes = s_portalBuilder.FloorCeilingPlanes(room, portal);

            foreach (PortalPlaneArea planeArea in planes)
                AddPortal(portal, s_portalBuilder.FloorCeilingQuad(room, planeArea, isCeiling), outPortals);

            if (portal.Effect == PortalEffectType.ClassicMirror)
                AddFloorCeilingMirrors(room, portal, planes, isCeiling);
        }

        // TombEngine draws every reflected object once for each mirror of the room and does not clip a mirror to its area, so a
        // floor or ceiling mirror gets one mirror plane per tilt of its sectors, not one per plane: sectors with the same tilt at
        // another height would show every reflection once per height. The plane is the one of the first sector with that tilt,
        // spread over all sectors with that tilt.
        private void AddFloorCeilingMirrors(Room room, PortalInstance portal, List<PortalPlaneArea> planes, bool isCeiling)
        {
            for (int i = 0; i < planes.Count; ++i)
            {
                PortalPlane portalPlane = planes[i].Plane;

                if (planes.Take(i).Any(earlier => earlier.Plane.HasSameTilt(portalPlane)))
                    continue;

                RectangleInt2 tiltArea = planes[i].Area;

                for (int j = i + 1; j < planes.Count; ++j)
                {
                    if (planes[j].Plane.HasSameTilt(portalPlane))
                        tiltArea = tiltArea.Union(planes[j].Area);
                }

                AddMirror(room, portal, s_portalBuilder.FloorCeilingQuad(room, new PortalPlaneArea(portalPlane, tiltArea), isCeiling));
            }
        }

        // Adds the mirror of a mirror portal, unless the room has a mirror in that plane already: the plane of the quad in world coordinates (Y down),
        // with the normal of the quad and the distance that puts its corners in the plane.
        private void AddMirror(Room room, PortalInstance portal, PortalQuad quad)
        {
            VectorInt3 normal = quad.Normal;
            VectorInt3 corner = quad.Vertices[0];
            long distance = -((long)normal.X * (room.WorldPos.X + corner.X) + (long)normal.Y * corner.Y + (long)normal.Z * (room.WorldPos.Z + corner.Z));

            var mirror = new TombEngineMirror
            {
                Room = (short)_roomRemapping[room],
                Plane = new Vector4(normal.X, normal.Y, normal.Z, distance),
                ReflectLara = portal.Properties.ReflectLara,
                ReflectMoveables = portal.Properties.ReflectMoveables,
                ReflectStatics = portal.Properties.ReflectStatics,
                ReflectSprites = portal.Properties.ReflectSprites,
                ReflectLights = portal.Properties.ReflectLights
            };

            if (!_mirrors.Any(m => m.Room == mirror.Room && m.Plane == mirror.Plane))
                _mirrors.Add(mirror);
        }

		private TombEngineBucket GetOrAddBucket(int textureId, byte blendMode, int materialIndex, int animatedSequence, Dictionary<TombEngineMaterial, TombEngineBucket> buckets)
		{
			var material = new TombEngineMaterial()
			{
				Texture = textureId,
				BlendMode = blendMode,
				Animated = animatedSequence >= 0,
				AnimatedSequence = animatedSequence,
				MaterialIndex = materialIndex
			};

			if (!buckets.ContainsKey(material))
                buckets.Add(material, new TombEngineBucket { Material = material });

            return buckets[material];
        }

		private void PrepareRoomsBuckets()
        {
            foreach (TombEngineRoom room in _tempRooms.Values)
                PrepareRoomBuckets(room);

            _progressReporter.ReportInfo("Averaging room normals");
            _roomNormals.Assign(_tempRooms.Values);
		}

		private void PrepareRoomBuckets(TombEngineRoom room)
        {
            // Build buckets and assign texture coordinates
            var textures = _textureInfoManager.GetObjectTextures();
            var buckets = new Dictionary<TombEngineMaterial, TombEngineBucket>(new TombEngineMaterial.TombEngineMaterialComparer());
           
            foreach (var poly in room.Polygons)
            {
                poly.AnimatedSequence = -1;
                poly.AnimatedFrame = -1;

                if (poly.Animated)
                {
                    var animInfo = _textureInfoManager.GetAnimatedTexture(poly.TextureId);
                    if (animInfo != null)
                    {
                        poly.AnimatedSequence = animInfo.Item1;
                        poly.AnimatedFrame = animInfo.Item2;
                        Console.WriteLine(animInfo.Item1);
                    }
                }

                var bucket = GetOrAddBucket(textures[poly.TextureId].AtlasIndex, poly.BlendMode, poly.MaterialIndex, poly.AnimatedSequence, buckets);

                var texture = textures[poly.TextureId];

                if (poly.Shape == TombEnginePolygonShape.Quad)
                {
                    for (int n = 0; n < 4; n++)
                    {
                        poly.TextureCoordinates.Add(texture.TexCoordFloat[n]);
                        poly.Normals.Add(Vector3.Zero);
                        poly.Tangents.Add(Vector3.Zero);
                        poly.Binormals.Add(Vector3.Zero);
                    }

                    bucket.Polygons.Add(poly);

                }
                else
                {
                    for (int n = 0; n < 3; n++)
                    {
                        poly.TextureCoordinates.Add(texture.TexCoordFloat[n]);
                        poly.Normals.Add(Vector3.Zero);
                        poly.Tangents.Add(Vector3.Zero);
                        poly.Binormals.Add(Vector3.Zero);
                    }

                    bucket.Polygons.Add(poly);
                }
            }

            room.Buckets = buckets.Values.ToList();
            room.Buckets.Sort(TombEngineBucketComparer.Instance);
        }
    }
}
