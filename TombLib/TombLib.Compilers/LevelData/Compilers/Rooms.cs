#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombLib.LevelData.Compilers.Collision;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.Lighting;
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
        private static readonly PortalBuilder s_portalBuilder = new(ClassicPortalRules.Instance);

        private readonly Dictionary<Room, int> _roomRemapping = new Dictionary<Room, int>(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<tr_room_portal, PortalInstance> _portalRemapping = new Dictionary<tr_room_portal, PortalInstance>();
        private readonly List<Room> _roomUnmapping = new List<Room>();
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
            });
        }

        private ShadeMatchRoom<uint> ShadeMatchRoomOf(tr_room room, ClassicShadeColorRules rules) => new()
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
            Positions = [.. room.Vertices.Select(vertex => new Vector3(vertex.Position.X, vertex.Position.Y, vertex.Position.Z))],
            Colors = [.. room.Vertices.Select(rules.Read)]
        };

        private Vector3 CalculateLightForCustomVertex(Room room, Vector3 position, Vector3 normal, bool forImportedGeometry, Vector3 ambientColor)
            => MergedGeometryLight.Sum(room, position, normal, forImportedGeometry, ambientColor) * (1.0f / 128.0f);

        private tr_room BuildRoom(Room room)
        {
            tr_color roomAmbientColor = PackColorTo24Bit(room.Properties.AmbientLight);

            int maxDimensions = _limits[Limit.RoomDimensions];
            if (room.NumXSectors > maxDimensions || room.NumZSectors > maxDimensions)
                _progressReporter.ReportWarn("Room '" + room + "' has " + room.NumXSectors + " by " + room.NumZSectors + " sectors, but " + _level.Settings.Engine.Name + " has room for " + maxDimensions +
                    " on a side, the border walls included. In the game its far walls turn up on the wrong side of the room. Make the room smaller or split it.");

            var newRoom = new tr_room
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
                Flags = 0x40
            };

            // Store ambient intensity
            if (_format.HasGrayRoomLight)
                newRoom.AmbientIntensity = PackColorTo13BitGrayscale(room.Properties.AmbientLight);
            else
                newRoom.AmbientIntensity = ((uint)roomAmbientColor.Red << 16) |
                                           ((uint)roomAmbientColor.Green << 8) |
                                                  roomAmbientColor.Blue;

            // Room flags
            if (room.Properties.FlagHorizon)
                newRoom.Flags |= 0x0008;
            if (room.Properties.FlagOutside)
                newRoom.Flags |= 0x0020;

            // Flags of some engines
            RoomRules roomRules = _fileEngine.Rooms;
            if (roomRules.HasDamage && room.Properties.FlagDamage)
                newRoom.Flags |= 0x0010;
            if (roomRules.HasCold && room.Properties.FlagCold)
                newRoom.Flags |= 0x1000;
            if (roomRules.HasLensFlareSwitch && room.Properties.FlagNoLensflare)
                newRoom.Flags |= 0x0080;

            // Room type
            switch (room.Properties.Type)
            {
                case RoomType.Water:
                    newRoom.Flags |= 0x0001;
                    break;
                case RoomType.Quicksand:
                    // TRX has quicksand in games whose file format is the one of an engine without it
                    if (_level.Settings.Engine.Rooms.Types.Contains(RoomType.Quicksand))
                        newRoom.Flags |= _format.QuicksandRoomFlag;
                    else
                        _progressReporter.ReportWarn("Room '" + room + "' is a quicksand room, but " + _level.Settings.Engine.Name + " has no quicksand. Lara moves in it as in a dry room. Choose another room type.");
                    break;
                case RoomType.Rain:
                    if (roomRules.Types.Contains(RoomType.Rain)) newRoom.Flags |= 0x0800;
                    break;
                case RoomType.Snow:
                    if (roomRules.Types.Contains(RoomType.Snow)) newRoom.Flags |= 0x0400;
                    break;
            }

            RoomLighting lighting = RoomLighting.Of(room, room.Portals, waterGlows: !roomRules.GlowsWaterItself);
            RoomLightEffect lightEffect = lighting.Effect;
            RoomLightInterpolationMode interpMode = lighting.InterpolationMode;
            List<PortalInstance> waterPortals = lighting.WaterPortals;

            // Light effect
            // WARNING: DO NOT use raw value of 1 in WaterScheme ever with classic tomb engines,
            // it will result in broken effect.

            newRoom.WaterScheme = lighting.WaterScheme;

            switch (lightEffect)
            {
                case RoomLightEffect.GlowAndMovement:
                    newRoom.LightMode = 3; // Used in TR2 only
                    newRoom.Flags |= 0x0100;
                    break;

                case RoomLightEffect.Movement:
                    newRoom.LightMode = 1; // Used in TR2 only
                    break;

                case RoomLightEffect.Glow:
                case RoomLightEffect.Mist:
                    newRoom.Flags |= 0x0100;
                    newRoom.LightMode = 2; // Used in TR2 only
                    break;

                case RoomLightEffect.Reflection:
                    newRoom.Flags |= 0x0200;
                    newRoom.LightMode = 2; // Used in TR2 only
                    break;
            }

            // Generate geometry
            {
                // Add room geometry

                var roomVertices = new List<tr_room_vertex>();
                var roomVertexMerger = new RoomVertexMerger<tr_room_vertex>(room, roomVertices, ClassicRoomGeometryRules.Instance);

                var roomTriangles = new List<tr_face3>();
                var roomQuads = new List<tr_face4>();

                // Add room's own geometry

                bool hasDoubleSidedFaces = _fileEngine.Textures.HasDoubleSidedFaces;

                foreach (RoomGeometryFace face in RoomGeometryFaces.Written(room, _level.Settings.Engine.Textures.MaxFaceSpan, _progressReporter))
                {
                    var doubleSided = hasDoubleSidedFaces && face.Texture.DoubleSided;
                    var copyFace    = !hasDoubleSidedFaces && face.Texture.DoubleSided;

                    ushort vertex0Index = (ushort)roomVertexMerger.GetOrAdd(face.Corner0, 0);
                    ushort vertex1Index = (ushort)roomVertexMerger.GetOrAdd(face.Corner1, 1);
                    ushort vertex2Index = (ushort)roomVertexMerger.GetOrAdd(face.Corner2, 2);

                    if (face.Shape == FaceShape.Quad)
                    {
                        ushort vertex3Index = (ushort)roomVertexMerger.GetOrAdd(face.Corner3, 3);

                        if (_format.HasColorInRoomVertices)
                            SetRoomNormal(room, roomVertices, face, vertex0Index, vertex1Index, vertex2Index, vertex3Index);

                        var result = _textureInfoManager.AddTexture(new TextureRequest(face.FrontTexture, TextureDestination.RoomOrAggressive, IsForTriangle: false));
                        roomQuads.Add(result.CreateFace4(new ushort[] { vertex0Index, vertex1Index, vertex2Index, vertex3Index },
                                        doubleSided, 0));
                        if (copyFace)
                        {
                            result = _textureInfoManager.AddTexture(new TextureRequest(face.BackTexture, TextureDestination.RoomOrAggressive, IsForTriangle: false));
                            roomQuads.Add(result.CreateFace4(new ushort[] { vertex3Index, vertex2Index, vertex1Index, vertex0Index },
                                            doubleSided, 0));
                        }
                    }
                    else
                    {
                        if (_format.HasColorInRoomVertices)
                            SetRoomNormal(room, roomVertices, face, vertex0Index, vertex1Index, vertex2Index);

                        var result = _textureInfoManager.AddTexture(new TextureRequest(face.FrontTexture, TextureDestination.RoomOrAggressive, IsForTriangle: true));

                        result.AddTriangle(new ushort[] { vertex0Index, vertex1Index, vertex2Index }, doubleSided, 0, roomQuads, roomTriangles);

                        if (copyFace)
                        {
                            result = _textureInfoManager.AddTexture(new TextureRequest(face.BackTexture, TextureDestination.RoomOrAggressive, IsForTriangle: true));
                            result.AddTriangle(new ushort[] { vertex2Index, vertex1Index, vertex0Index }, doubleSided, 0, roomQuads, roomTriangles);
                        }
                    }
                }

                // Merge static meshes

                if (!_level.Settings.FastMode)
                    foreach (var staticMesh in room.Objects.OfType<StaticInstance>())
                    {
                        // Check if static Mesh is in the Auto Merge list
                        var entry = _level.Settings.AutoStaticMeshMerges.Find((mergeEntry) =>
                            mergeEntry.meshId == staticMesh.WadObjectId.TypeId);

                        if (entry == null)
                            continue;

                        bool interpretShadesAsEffect = entry.InterpretShadesAsEffect;
                        bool clearShades = entry.ClearShades;
                        int meshVertexBase = roomVertices.Count;
                        var worldTransform = staticMesh.RotationMatrix *
                                             Matrix4x4.CreateTranslation(staticMesh.Position);
                        var normalTransform = staticMesh.RotationMatrix;
                        WadStatic wadStatic = _level.Settings.WadTryGetStatic(staticMesh.WadObjectId);

                        if (wadStatic == null || wadStatic.Mesh == null)
                            continue;

                        for (int j = 0; j < wadStatic.Mesh.VertexPositions.Count; j++)
                        {
                            // Apply the transform to the vertex
                            Vector3 position = MathC.HomogenousTransform(wadStatic.Mesh.VertexPositions[j], worldTransform);
                            Vector3 normal = MathC.HomogenousTransform(wadStatic.Mesh.VertexNormals[j], normalTransform);
                            normal = Vector3.Normalize(normal);
                            int lightingEffect = 0;
                            float shade = 1.0f;
                            if (interpretShadesAsEffect && roomRules.HasVertexEffects)
                            {
                                if (j < wadStatic.Mesh.VertexColors.Count)
                                {
                                    var luma = wadStatic.Mesh.VertexColors[j].GetLuma();
                                    if (luma < 0.5f) lightingEffect = 0x2000;   // Movement
                                    else if (luma < 1.0f) lightingEffect = 0x4000; // Glow
                                }
                            }
                            else
                            {
                                // If we have vertex colors, use them as a luma factor for the resulting vertex color
                                if (!clearShades && j < wadStatic.Mesh.VertexColors.Count)
                                    shade = wadStatic.Mesh.VertexColors[j].GetLuma();

                                // Use native wad2 vertex effect values to assign vertex flags.
                                // Since legacy engines doesn't support individual values, we convert any value to a flag.

                                if (roomRules.HasVertexEffects && wadStatic.Mesh.HasAttributes)
                                {
                                    if (wadStatic.Mesh.VertexAttributes[j].Move > 0)
                                        lightingEffect |= 0x2000; // Movement

                                    if (wadStatic.Mesh.VertexAttributes[j].Glow > 0)
                                        lightingEffect |= 0x4000; // Glow
                                }
                            }
                            Vector3 color;
                            if (!entry.TintAsAmbient)
                            {
                                color = CalculateLightForCustomVertex(room, position, normal, false, room.Properties.AmbientLight * 128);
                                // Apply Shade factor
                                color *= shade;
                                // Apply Instance Color
                                color *= staticMesh.Color;
                            }
                            else
                            {
                                color = CalculateLightForCustomVertex(room, position, normal, false, staticMesh.Color * 128);
                                //Apply Shade factor
                                color *= shade;
                            }
                            var vertexColor = PackLightColor(color, _level.Settings);
                            var trVertex = new tr_room_vertex
                            {
                                Position = new tr_vertex
                                {
                                    X = (short)position.X,
                                    Y = (short)-(position.Y + room.WorldPos.Y),
                                    Z = (short)position.Z
                                },
                                Lighting1 = vertexColor.Item1,
                                Lighting2 = vertexColor.Item2,
                                Attributes = (ushort)lightingEffect
                            };
                            roomVertices.Add(trVertex);
                        }

                        for (int i = 0; i < wadStatic.Mesh.Polys.Count; i++)
                        {
                            WadPolygon poly = wadStatic.Mesh.Polys[i];
                            ushort index0 = (ushort)(poly.Index0 + meshVertexBase);
                            ushort index1 = (ushort)(poly.Index1 + meshVertexBase);
                            ushort index2 = (ushort)(poly.Index2 + meshVertexBase);
                            ushort index3 = (ushort)(poly.Index3 + meshVertexBase);

                            // Avoid degenerate triangles
                            if (new ushort[] { index0, index1, index2, index3 }.Distinct().Count() < 3)
                            {
                                continue;
                            }

                            var texture = poly.Texture;
                            texture.ClampToBounds();

                            var doubleSided = hasDoubleSidedFaces && texture.DoubleSided;
                            var copyFace = !hasDoubleSidedFaces && texture.DoubleSided;

                            if (poly.IsTriangle)
                            {
                                var result = _textureInfoManager.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, IsForTriangle: true));
                                result.AddTriangle(new ushort[] { index0, index1, index2 }, doubleSided, 0, roomQuads, roomTriangles);
                            }
                            else
                            {
                                var result = _textureInfoManager.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, IsForTriangle: false));
                                tr_face4 quad = result.CreateFace4(new ushort[] { index0, index1, index2, index3 }, doubleSided, 0);
                                roomQuads.Add(quad);
                            }

                            if (copyFace)
                            {
                                if (poly.IsTriangle)
                                {
                                    texture.Mirror(true);
                                    var result = _textureInfoManager.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, IsForTriangle: true));
                                    result.AddTriangle(new ushort[] { index2, index1, index0 }, doubleSided, 0, roomQuads, roomTriangles);
                                }
                                else
                                {
                                    texture.Mirror();
                                    var result = _textureInfoManager.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, IsForTriangle: false));
                                    tr_face4 quad = result.CreateFace4(new ushort[] { index3, index2, index1, index0 }, doubleSided, 0);
                                    roomQuads.Add(quad);
                                }
                            }
                        }
                    }

                // Add geometry imported objects

                foreach (var geometry in room.Objects.OfType<ImportedGeometryInstance>())
                {
                    if (geometry.Model?.LoadedModel == null)
                        continue;

                    var meshes = geometry.Model.LoadedModel.Meshes;
                    var worldTransform = geometry.RotationMatrix *
                                         Matrix4x4.CreateScale(geometry.Scale) *
                                         Matrix4x4.CreateTranslation(geometry.Position);
                    var normalTransform = geometry.RotationMatrix;
                    var indexList = new List<int>();
                    int baseIndex = 0;

                    foreach (var mesh in meshes)
                    {
                        int currentMeshIndexCount = 0;

                        for (int j = 0; j < mesh.Vertices.Count; j++)
                        {
                            var vertex = mesh.Vertices[j];

                            // Since imported geometry can be used as reimported room mesh, we need to make sure
                            // coordinates are integer to comply with portal positions, so the portal shading
                            // will later work correctly. While technically rounding vertex positions is incorrect,
                            // thankfully TR engines use large-scale coordinate system, so we can ignore such precision loss.

                            vertex.Position = MathC.Round(vertex.Position);

                            // Apply the transform to the vertex
                            Vector3 position = MathC.HomogenousTransform(vertex.Position, worldTransform);
                            Vector3 normal = MathC.HomogenousTransform(vertex.Normal, normalTransform);
                            normal = Vector3.Normalize(normal);

                            var trVertex = new tr_room_vertex
                            {
                                Position = new tr_vertex
                                {
                                    X = (short)position.X,
                                    Y = (short)-(position.Y + room.WorldPos.Y),
                                    Z = (short)position.Z
                                },
                                Lighting1 = 0,
                                Lighting2 = 0,
                                Attributes = 0
                            };

                            // Pack the light according to chosen lighting model
                            if (geometry.LightingModel == ImportedGeometryLightingModel.VertexColors)
                            {
                                var color = PackLightColor(vertex.Color * geometry.Color, _level.Settings);
                                trVertex.Lighting1 = color.Item1;
                                trVertex.Lighting2 = color.Item2;
                            }
                            else if (geometry.LightingModel == ImportedGeometryLightingModel.CalculateFromLightsInRoom)
                            {
                                var color = PackLightColor(CalculateLightForCustomVertex(room, position, normal, true, room.Properties.AmbientLight * geometry.Color * 128), _level.Settings);
                                trVertex.Lighting1 = color.Item1;
                                trVertex.Lighting2 = color.Item2;
                            }
                            else if (geometry.LightingModel == ImportedGeometryLightingModel.TintAsAmbient)
                            {
                                var color = PackLightColor(geometry.Color, _level.Settings);
                                trVertex.Lighting1 = color.Item1;
                                trVertex.Lighting2 = color.Item2;
                            }
                            else
                            {
                                var color = PackLightColor(room.Properties.AmbientLight * geometry.Color, _level.Settings);
                                trVertex.Lighting1 = color.Item1;
                                trVertex.Lighting2 = color.Item2;
                            }

                            indexList.Add(ImportedGeometryVertices.GetOrAdd(geometry, trVertex, roomVertices));
                            currentMeshIndexCount++;
                        }

                        int currentVertexIndex = 0;

                        foreach (var submesh in mesh.Submeshes)
                        {
                            for (int j = 0; j < submesh.Value.Indices.Count; j += 3, currentVertexIndex += 3)
                            {
                                ushort index0 = (ushort)(indexList[baseIndex + currentVertexIndex + 0]);
                                ushort index1 = (ushort)(indexList[baseIndex + currentVertexIndex + 1]);
                                ushort index2 = (ushort)(indexList[baseIndex + currentVertexIndex + 2]);

                                // Avoid degenerate triangles
                                if (new ushort[] { index0, index1, index2 }.Distinct().Count() < 3)
                                {
                                    continue;
                                }

                                // TODO Move texture area into the mesh
                                TextureArea texture = new TextureArea();
                                texture.DoubleSided = submesh.Key.DoubleSided;
                                texture.BlendMode = submesh.Key.AdditiveBlending ? BlendMode.Additive : BlendMode.Normal;
                                texture.Texture = submesh.Value.Material.Texture;
                                texture.TexCoord0 = mesh.Vertices[submesh.Value.Indices[j + 0]].UV;
                                texture.TexCoord1 = mesh.Vertices[submesh.Value.Indices[j + 1]].UV;
                                texture.TexCoord2 = mesh.Vertices[submesh.Value.Indices[j + 2]].UV;
                                texture.TexCoord3 = texture.TexCoord2;

                                if (geometry.Model.Info.MappedUV)
                                    texture.SetParentArea(_limits[Limit.TexPageSize]);

                                texture.ClampToBounds();

                                var doubleSided = hasDoubleSidedFaces && texture.DoubleSided;
                                var copyFace    = !hasDoubleSidedFaces && texture.DoubleSided;

                                var result = _textureInfoManager.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, IsForTriangle: true));
                                result.AddTriangle(new ushort[] { index0, index1, index2 }, doubleSided, 0, roomQuads, roomTriangles);

                                if (copyFace)
                                {
                                    texture.Mirror(true);
                                    result = _textureInfoManager.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, IsForTriangle: true));
                                    result.AddTriangle(new ushort[] { index2, index1, index0 }, doubleSided, 0, roomQuads, roomTriangles);
                                }
                            }
                        }

                        baseIndex += currentMeshIndexCount;
                    }
                }

                // Check for the limits reached

                int maxPolyCount = _limits[Limit.RoomFaceCount];
                int numPolygons  = roomQuads.Count + roomTriangles.Count;
                if (numPolygons > maxPolyCount)
                    _progressReporter.ReportWarn("Room '" + room.Name + "' has " + numPolygons + " polygons, while limit is around " + maxPolyCount + ". Try to unmerge statics or remove some imported geometry objects.");

                // Assign vertex effects

                List<PortalSurface> portalSurfaces = [.. room.Portals.Select(portal => new PortalSurface(portal))];

                for (int i = 0; i < roomVertices.Count; ++i)
                {
                    var trVertex = roomVertices[i];
                    ushort flags = 0x0000;

                    bool allowMovement = true;
                    bool allowGlow = true;

                    var position = new VectorInt3(trVertex.Position.X, trVertex.Position.Y, trVertex.Position.Z);

                    foreach (PortalSurface surface in portalSurfaces)
                    {
                        PortalInstance portal = surface.Portal;
                        Room roomBehind = surface.RoomBehind;

                        var xv = trVertex.Position.X / (int)Level.SectorSizeUnit;
                        var zv = trVertex.Position.Z / (int)Level.SectorSizeUnit;

                        RoomLightEffect otherRoomLightEffect = RoomLighting.EffectOf(roomBehind.Properties);

                        // Check for imported geometry out of room bounds
                        if (xv > 0 && zv > 0 && xv < room.NumXSectors && zv < room.NumZSectors)
                        {
                            PortalCorner corner = PortalCorner.Of(room, portal.Direction, xv, zv);
                            bool isTraversablePortal = corner.IsTraversable;

                            // A bit complex but working code for water surface movement.
                            // Works better than winroomedit as it takes adjacent portals into account.
                            if (waterPortals.Contains(portal) && surface.IsLevelOffEdge(position))
                            {
                                // A candidate vertex must belong to portal sectors, non triangular, not wall, not solid floor
                                if (corner.IsOpenSurface)
                                {
                                    flags |= 0x2000;
                                }
                            }

                            if (lightEffect == RoomLightEffect.Mist && portal.Direction == PortalDirection.Floor && isTraversablePortal)
                            {
                                // Assign mist, if set, for vertices inside portal
                                if (surface.ContainsInside(position))
                                {
                                    flags |= 0x4000;
                                    break;
                                }
                            }
                            else if (lightEffect == RoomLightEffect.Reflection && portal.Direction == PortalDirection.Floor &&
                                ((room.Properties.Type == RoomType.Water || room.Properties.Type == RoomType.Quicksand) != (roomBehind.Properties.Type == RoomType.Water || roomBehind.Properties.Type == RoomType.Quicksand)))
                            {
                                // Assign reflection, if set, for all enclosed portal faces
                                if (surface.Contains(position))
                                {
                                    flags |= 0x4000;
                                    break;
                                }
                            }
                            else if ((lightEffect == RoomLightEffect.Movement || lightEffect == RoomLightEffect.GlowAndMovement)
                                    || _format.HasNoMovementFlagInRoomVertices) // Always check portal edges where the 0x8000 "no movement" flag is written
                            {
                                // Disable movement for portal faces
                                if (surface.Contains(position))
                                {
                                    // Still allow movement, if adjoining room has very same properties
                                    if (!(otherRoomLightEffect == lightEffect &&
                                          roomBehind.Properties.LightEffectStrength == room.Properties.LightEffectStrength))
                                        allowMovement = false;
                                }
                            }

                            if (lightEffect == RoomLightEffect.Glow || lightEffect == RoomLightEffect.GlowAndMovement)
                            {
                                // Apply effect on all faces, if room light interp mode is sharp-cut
                                if (interpMode != RoomLightInterpolationMode.NoInterpolate)
                                {
                                    // Disable glow for portal faces
                                    if (surface.Contains(position))
                                    {
                                        // Still allow glow, if adjoining room has very same properties
                                        if (!((otherRoomLightEffect == RoomLightEffect.Glow ||
                                               otherRoomLightEffect == RoomLightEffect.GlowAndMovement) &&
                                               roomBehind.Properties.LightEffectStrength == room.Properties.LightEffectStrength))
                                            allowGlow = false;
                                    }
                                }
                            }
                        }
                    }

                    if (allowMovement && (lightEffect == RoomLightEffect.Movement || lightEffect == RoomLightEffect.GlowAndMovement))
                        flags |= 0x2000;
                    if (allowGlow     && (lightEffect == RoomLightEffect.Glow     || lightEffect == RoomLightEffect.GlowAndMovement))
                        flags |= 0x4000;

                    // Remap vertex flags to LightEffect intensity for TR2.
                    // FIXME: In original TR2 winroomedit and Dxtre3d, intensity value was based on dummy light object
                    // placed in a room. As we don't have this mechanism yet, just assign effect to whole room.

                    if (_format.HasLightStrengthInRoomVertices)
                    {
                        bool glowMapped = (flags & 0x4000) == 0x4000;
                        bool moveMapped = (flags & 0x2000) == 0x2000;

                        // Clear existing flags
                        flags = 0x0000;

                        // Force remap if sunset effect is used.
                        // Also prevent hard edges on room transitions which was happening in original TR2 by checking allowMovement flag.
                        if (room.Properties.LightEffect == RoomLightEffect.Sunset)
                        {
                            if (allowMovement)
                                flags = (ushort)(17 + room.Properties.LightEffectStrength * 3.25f); // Closest to max. value of 30
                            else
                                flags = (ushort)16;
                        }
                        else if (room.Properties.LightEffect != RoomLightEffect.None)
                        {
                            // Remap TR3+ glow / movement to TR2 glow / flicker
                            if (glowMapped || moveMapped)
                                flags = (ushort)(16 - room.Properties.LightEffectStrength * 3.0f); // Closest to max. value of 15
                            else
                                flags = (ushort)16;
                        }
                    }

                    // Additionally set "no movement" flag for water rooms. This feature is present in TR2-3, in later games
                    // 0x8000 flag is broken.
                    if (_format.HasNoMovementFlagInRoomVertices && !allowMovement)
                        flags |= 0x8000;

                    if (lightEffect == RoomLightEffect.None && trVertex.Attributes != 0x0000)
                    {
                        // Workaround for desynced water reflections (possibly make it an option in TombEngine?)
                        // If vertex already has attribute assigned (e.g. merged statics), only apply it in case room has no
                        // global vertex effect. It is necessary because if original vertex effect is different from global room vertex
                        // effect, and (possibly) vertex count doesn't match seed, vertex effect seed may become desynced.
                        // This is original TR renderer bug and should be resolved in TombEngine DX11 renderer.
                        // Do not remove this condition.
                    }
                    else
                        trVertex.Attributes = flags;

                    roomVertices[i] = trVertex;
                }

                // Add sprites and dummy vertices for them

                newRoom.Sprites = new List<tr_room_sprite>();
                if (_fileEngine.Objects.HasRoomSprites)
                    foreach (var sprite in room.Objects.OfType<SpriteInstance>())
                    {
                        if (!sprite.SpriteIsValid)
                        {
                            _progressReporter.ReportWarn(sprite.ToShortString() + " is not present in any of wads and won't be included.");
                            continue;
                        }

                        newRoom.Sprites.Add(new tr_room_sprite() { SpriteID = sprite.SpriteID, Vertex = roomVertices.Count });

                        // Where the game tints with the color, it has the same order as that of the other vertices.
                        var spriteTint = _fileEngine.Objects.RoomSpriteTint == RoomSpriteTint.Color ? sprite.Color : new Vector3(sprite.Color.Z, sprite.Color.Y, sprite.Color.X);
                        var spriteColor = PackLightColor(spriteTint, _level.Settings);

                        roomVertices.Add(new tr_room_vertex()
                        {
                            Position = new tr_vertex((short) (sprite.Position.X),
                                                     (short)-(room.WorldPos.Y + sprite.Position.Y),
                                                     (short) (sprite.Position.Z)),
                            Lighting1 = spriteColor.Item1,
                            Lighting2 = spriteColor.Item2
                        });
                    }

                // The sprites have vertices too, so this limit is checked behind them
                int maxVertexCount = _limits[Limit.RoomVertexCount];
                if (roomVertices.Count > maxVertexCount)
                {
                    string moreVertices = _level.Settings.Engine.Rooms.MoreRoomVerticesNote is string note ? " " + note : string.Empty;

                    _progressReporter.ReportWarn("Room '" + room.Name + "' has " + roomVertices.Count + " vertices, but " + _level.Settings.Engine.Name + " has room for " + maxVertexCount +
                        ". The game may crash or show wrong faces when Lara sees this room. Split the room, or put fewer imported geometry objects, merged static meshes and sprites into it." + moreVertices);
                }

                newRoom.Vertices = roomVertices;
                newRoom.Quads = roomQuads;
                newRoom.Triangles = roomTriangles;
            }

            // Build portals
            ConvertPortals(room, PortalBuilder.PortalsInSectorOrder(room), newRoom);
            ConvertSectors(room, newRoom);

            foreach (var instance in room.Objects.OfType<StaticInstance>())
            {
                // For TRNG statics chunk
                _staticsTable.Add(instance, newRoom.StaticMeshes.Count);

                // Calculate color / intensity
                var intensity1 = PackLightColor(new Vector3(instance.Color.Z, instance.Color.Y, instance.Color.X), _level.Settings).Item2;

                newRoom.StaticMeshes.Add(new tr_room_staticmesh
                {
                    X = (int)Math.Round(newRoom.Info.X + instance.Position.X),
                    Y = (int)-Math.Round(room.WorldPos.Y + instance.Position.Y),
                    Z = (int)Math.Round(newRoom.Info.Z + instance.Position.Z),
                    Rotation = (ushort)Math.Max(0, Math.Min(ushort.MaxValue,
                        Math.Round(instance.RotationY * (65536.0 / 360.0)))),
                    ObjectID = checked((ushort)instance.WadObjectId.TypeId),
                    Intensity1 = intensity1,
                    Intensity2 = _format.SecondStaticMeshLight(instance, intensity1)
                });
            }

            ConvertLights(room, newRoom);

            // TR4 skips the lights of a room without vertices, for example one whose faces are all invisible. One vertex that no face uses keeps them.
            // It lies in the middle of a sector, where it meets no vertex of another room.
            if (newRoom.Vertices.Count == 0 && newRoom.Lights.Count > 0)
            {
                const short MiddleOfSector = (short)(Level.SectorSizeUnit * 1.5f);
                var (lighting1, lighting2) = PackLightColor(room.Properties.AmbientLight, _level.Settings);

                newRoom.Vertices.Add(new tr_room_vertex
                {
                    Position = new tr_vertex(MiddleOfSector, (short)-room.WorldPos.Y, MiddleOfSector),
                    Lighting1 = lighting1,
                    Lighting2 = lighting2
                });
            }

            // Clear double-sided flag where the engine does not have it, so at least surfaces remain visible
            if (!_fileEngine.Textures.HasDoubleSidedFaces)
            {
                for (int i = 0; i < newRoom.Triangles.Count; i++)
                {
                    var tri = newRoom.Triangles[i];
                    if ((tri.Texture & 0x8000) == 0x8000)
                        tri.Texture = (ushort)(tri.Texture & 0x7FFF);
                }

                for (int i = 0; i < newRoom.Quads.Count; i++)
                {
                    var tri = newRoom.Quads[i];
                    if ((tri.Texture & 0x8000) == 0x8000)
                        tri.Texture = (ushort)(tri.Texture & 0x7FFF);
                }
            }

            return newRoom;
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
                    intensity = (ushort)Math.Min(_format.MaxLightIntensity, Math.Abs(light.Intensity) * 8191.0f);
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
                    if (room.GetFloorRoomConnectionInfo(new VectorInt2(x, z), true).TraversableType != Room.RoomConnectionType.NoPortal)
                        compiledSector.RoomBelow = (byte)_roomRemapping[sector.FloorPortal.AdjoiningRoom];
                    else
                        compiledSector.RoomBelow = 255;

                    if (room.GetCeilingRoomConnectionInfo(new VectorInt2(x, z), true).TraversableType != Room.RoomConnectionType.NoPortal)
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

        private void ConvertPortals(Room room, IEnumerable<PortalInstance> portals, tr_room newRoom)
        {
            foreach (var portal in portals)
            {
                foreach (PortalQuad quad in s_portalBuilder.Quads(room, portal))
                {
                    var portalToAdd = new tr_room_portal
                    {
                        AdjoiningRoom = (ushort)_roomRemapping[portal.AdjoiningRoom],
                        Vertices = [.. quad.Vertices.Select(ToVertex)],
                        Normal = ToVertex(quad.Normal)
                    };

                    _portalRemapping.TryAdd(portalToAdd, portal);
                    newRoom.Portals.Add(portalToAdd);
                }
            }
        }

        private static tr_vertex ToVertex(VectorInt3 point)
            => new tr_vertex((short)point.X, (short)point.Y, (short)point.Z);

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

        private static Vector3 GetRoomNormal(Vector3 v0, Vector3 v1, Vector3 v2)
        {
            // Calculate the normal
            Vector3 e1 = v1 - v0;
            Vector3 e2 = v2 - v0;
            return Vector3.Normalize(Vector3.Cross(e1, e2));
        }

        // TR5 keeps a normal per vertex: the normal of the first triangle of the last face that uses the vertex.
        private static void SetRoomNormal(Room room, List<tr_room_vertex> roomVertices, RoomGeometryFace face, params ushort[] vertexIndices)
        {
            var positions = room.RoomGeometry.VertexPositions;
            var normal = GetRoomNormal(positions[face.GeometryStart + 0], positions[face.GeometryStart + 1], positions[face.GeometryStart + 2]);

            foreach (ushort index in vertexIndices)
            {
                var trVertex = roomVertices[index];
                trVertex.Normal = normal;
                roomVertices[index] = trVertex;
            }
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
