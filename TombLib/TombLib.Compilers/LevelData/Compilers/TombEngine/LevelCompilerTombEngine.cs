using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Compilers.Objects;
using TombLib.LevelData.Engines;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers.TombEngine
{
    public sealed partial class LevelCompilerTombEngine : LevelCompiler
    {
        private sealed class TombEngineBucketComparer : IComparer<TombEngineBucket>
        {
            public static readonly TombEngineBucketComparer Instance = new();

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int Compare(TombEngineBucket x, TombEngineBucket y)
            {
                var a = x.Material;
                var b = y.Material;

                int c = a.MaterialIndex.CompareTo(b.MaterialIndex);
                if (c != 0) 
                    return c;

                 c = a.Texture.CompareTo(b.Texture);
                if (c != 0) 
                    return c;

                c = a.BlendMode.CompareTo(b.BlendMode);
                if (c != 0) 
                    return c;

                return 0;
            }
        }

        private readonly Dictionary<Room, TombEngineRoom> _tempRooms = new Dictionary<Room, TombEngineRoom>(ReferenceEqualityComparer.Instance);

        private readonly ScriptIdTable<IHasScriptID> _scriptingIdsTable;
        private readonly List<ushort> _floorData = new List<ushort>();
        private readonly List<TombEngineMesh> _meshes = new List<TombEngineMesh>();
        private readonly List<int> _meshTrees = new List<int>();
        private List<TombEngineMoveable> _moveables = new List<TombEngineMoveable>();
        private readonly List<TombEngineStaticMesh> _staticMeshes = new List<TombEngineStaticMesh>();

        private List<TombEngineSpriteTexture> _spriteTextures = new List<TombEngineSpriteTexture>();
        private List<tr_sprite_sequence> _spriteSequences = new List<tr_sprite_sequence>();
        private readonly List<TombEngineCamera> _cameras = new List<TombEngineCamera>();
        private readonly List<TombEngineSink> _sinks = new List<TombEngineSink>();
        private readonly List<TombEngineFlybyCamera> _flyByCameras = new List<TombEngineFlybyCamera>();
        private readonly List<TombEngineSoundSource> _soundSources = new List<TombEngineSoundSource>();
        private List<TombEngineBox> _boxes = new List<TombEngineBox>();
        private List<TombEngineOverlap> _overlaps = new List<TombEngineOverlap>();
        private List<TombEngineZoneGroup> _zones = new List<TombEngineZoneGroup>();
        private List<TombEngineMirror> _mirrors = new List<TombEngineMirror>();

        private readonly List<TombEngineItem> _items = new List<TombEngineItem>();
        private List<TombEngineAiItem> _aiItems = new List<TombEngineAiItem>();
        private KeyValuePair<int, string> _luaPropertyScriptBlob = new KeyValuePair<int, string>();

        private TombEngineTexInfoManager _textureInfoManager;

        // Temporary dictionaries for mapping editor IDs to level IDs
        private Dictionary<MoveableInstance, int> _moveablesTable;
        private Dictionary<MoveableInstance, int> _aiObjectsTable;
        private CameraTables _cameraTables;

        // Collected game limits
        private Dictionary<Limit, int> _limits;

        private Dictionary<string, MaterialData> _materialDictionary = new Dictionary<string, MaterialData>(StringComparer.OrdinalIgnoreCase);
        private List<string> _materialNames = new List<string>();

        public LevelCompilerTombEngine(Level level, string dest, IProgressReporter progressReporter)
            : base(level, dest, progressReporter)
        {
            _scriptingIdsTable = level.GlobalScriptingIdsTable.Clone();

            EngineSpec engine = level.Settings.Engine;

            _limits = new Dictionary<Limit, int>();
            foreach (Limit limit in Enum.GetValues(typeof(Limit)))
                _limits.Add(limit, engine.LimitOf(limit));
        }

        public override CompilerStatistics CompileLevel(CancellationToken cancelToken)
        {
            ReportProgress(0, "Tomb Engine Level Compiler");

            if (_level.Settings.Wads.All(wad => wad.Wad == null))
                throw new NotSupportedException("A wad must be loaded to compile the final level.");

            CheckTombEngineVersion();

            _textureInfoManager = new TombEngineTexInfoManager(_level, _progressReporter, _limits[Limit.TexPageSize]);

            BuildMaterials();

            // Prepare level data in parallel to the sounds
            ConvertWad2DataToTombEngine();

            cancelToken.ThrowIfCancellationRequested();

            BuildRooms(cancelToken);

            cancelToken.ThrowIfCancellationRequested();

            // Compile textures
            ReportProgress(30, "Packing textures");
            _textureInfoManager.LayOutAllData();

            ReportProgress(35, "   Number of processed texture fragments: " + _textureInfoManager.TexturesCount);
            ReportProgress(35, "   Number of anim texture sequences: " + _textureInfoManager.AnimatedTextures.Count);

            cancelToken.ThrowIfCancellationRequested();

            BuildPathFindingData();

            cancelToken.ThrowIfCancellationRequested();

            PrepareSoundSources();
            PrepareItems();
            BuildCamerasAndSinks();

            cancelToken.ThrowIfCancellationRequested();

            BuildFloorData();
            BuildSprites();
            PrepareRoomsBuckets();
            PrepareMeshBuckets();

            cancelToken.ThrowIfCancellationRequested();

            _progressReporter.ReportInfo("\nWriting level file...\n");

            BuildLuaPropertyScript();

            // A cancel that comes while the file is written, or node scripts that cannot be copied, keep the old file.
            SafeFileWriter.Write(_dest, stream =>
            {
                WriteLevelTombEngine(stream);
                cancelToken.ThrowIfCancellationRequested();

                CopyNodeScripts();
                cancelToken.ThrowIfCancellationRequested();
            });

            _progressReporter.ReportInfo("\nOutput file: " + _dest);

            // Return statistics
            return new CompilerStatistics
            {
                BoxCount = _boxes.Count,
                OverlapCount = _overlaps.Count,
                ObjectTextureCount = _textureInfoManager.TexturesCount,
            };
        }

        private void PrepareSoundSources()
        {
            ReportProgress(40, "Building sound sources");

            foreach (SoundSourceInstance instance in SoundSources.Collect(_level.ExistingRooms, _level.Settings, _progressReporter))
            {
                EnginePosition position = EnginePosition.Of(instance);

                // The low bits hold the flip map of the room, the high bits the rooms of the pair the sound plays in.
                int flags = 0;
                if (instance.Room.AlternateGroup >= 0)
                    flags = instance.Room.AlternateGroup;

                flags |= SoundSourceFlags(SoundSources.PlaysIn(instance));

                _soundSources.Add(new TombEngineSoundSource
                {
                    X = position.X,
                    Y = position.Y,
                    Z = position.Z,
                    SoundID = (ushort)instance.SoundId,
                    Flags = flags,
                    LuaName = instance.LuaName ?? string.Empty
                });
            }

            ReportProgress(41, "    Number of sound sources: " + _soundSources.Count);
        }

        private static ushort SoundSourceFlags(SoundSourceRooms rooms)
            => rooms switch
            {
                SoundSourceRooms.Base => 0x4000,
                SoundSourceRooms.Alternate => 0x2000,
                SoundSourceRooms.Both => 0x8000,
                _ => 0
            };

        private void BuildCamerasAndSinks()
        {
            ReportProgress(46, "Building cameras and sinks");

            _cameraTables = CameraTables.Collect(_level.ExistingRooms, ObjectTableRules.TombEngine);

            foreach (CameraInstance instance in _cameraTables.Cameras.Keys)
            {
                EnginePosition position = EnginePosition.Of(instance);

                int flags = 0;

                if (instance.CameraMode == CameraInstanceMode.Locked)
                    flags |= 0x0001;

                if (instance.GlideOut)
                    flags |= 0x0002;

                _cameras.Add(new TombEngineCamera
                {
                    X = position.X,
                    Y = position.Y,
                    Z = position.Z,
                    Room = (short)_roomRemapping[instance.Room],
                    Flags = flags,
                    Speed = instance.MoveTimer,
                    LuaName = instance.LuaName ?? string.Empty
                });
            }

            foreach (SinkInstance instance in _cameraTables.Sinks.Keys)
            {
                VectorInt2 sector = CameraTables.SectorOf(instance);
                TombEngineRoom tempRoom = _tempRooms[instance.Room];
                EnginePosition position = EnginePosition.Of(instance);

                _sinks.Add(new TombEngineSink
                {
                    X = position.X,
                    Y = position.Y,
                    Z = position.Z,
                    Strength = instance.Strength,
                    BoxIndex = tempRoom.Sectors[tempRoom.NumZSectors * sector.X + sector.Y].BoxIndex,
                    LuaName = instance.LuaName ?? string.Empty
                });
            }

            foreach (FlybyCameraInstance instance in _cameraTables.FlybyCameras.Keys)
            {
                FlybyCameraEntry entry = FlybyCameraEntry.Of(instance, _roomRemapping[instance.Room]);

                _flyByCameras.Add(new TombEngineFlybyCamera
                {
                    X = entry.Position.X,
                    Y = entry.Position.Y,
                    Z = entry.Position.Z,
                    Room = entry.Room,
                    FOV = entry.Fov,
                    Roll = entry.Roll,
                    Timer = entry.Timer,
                    Speed = entry.Speed,
                    Sequence = entry.Sequence,
                    Index = entry.Number,
                    // A flyby camera with bit 15 set does not work in TombEngine.
                    Flags = (ushort)(entry.Flags & 0x7FFF),
                    DirectionX = entry.Target.X,
                    DirectionY = entry.Target.Y,
                    DirectionZ = entry.Target.Z,
                    DofMode = (int)instance.DofMode,
                    DofDistance = instance.DofDistance,
                    DofRange = instance.DofRange,
                    DofStrength = instance.DofStrength
                });
            }

            _flyByCameras.Sort(new TombEngineFlybyCamera.ComparerFlyBy());
            FlybyCameraEntry.ReportDuplicates(_flyByCameras.Select(camera => (camera.Sequence, camera.Index)), _progressReporter);

            ReportProgress(47, "    Number of cameras: " + _cameraTables.Cameras.Count);
            ReportProgress(47, "    Number of flyby cameras: " + _flyByCameras.Count);
            ReportProgress(47, "    Number of sinks: " + _cameraTables.Sinks.Count);
        }

        private static TombEngineRoomSector GetSector(TombEngineRoom room, int x, int z)
        {
            return room.Sectors[room.NumZSectors * x + z];
        }

        private static void SaveSector(TombEngineRoom room, int x, int z, TombEngineRoomSector sector)
        {
            room.Sectors[room.NumZSectors * x + z] = sector;
        }

        private void PrepareItems()
        {
            ReportProgress(42, "Building items table");

            _moveablesTable = new Dictionary<MoveableInstance, int>(ReferenceEqualityComparer.Instance);
            _aiObjectsTable = new Dictionary<MoveableInstance, int>(ReferenceEqualityComparer.Instance);

            bool laraPlaced = false;

            MissingStatics.Report(_level.Settings, _level.ExistingRooms, _progressReporter);

            foreach (Room room in _level.ExistingRooms)
                foreach (var instance in room.Objects.OfType<MoveableInstance>())
                {
                    WadMoveable wadMoveable = _level.Settings.WadTryGetMoveable(instance.WadObjectId);
                    if (wadMoveable == null)
                    {
                        _progressReporter.ReportWarn("Moveable '" + instance + "' was not included in the level because it is missing the *.wad file.");
                        continue;
                    }

                    if (wadMoveable.Id.TypeId == 0)
                    {
                        if (laraPlaced)
                        {
                            _progressReporter.ReportWarn("Extra Lara was found and removed from room " + instance.Room + " to prevent crashes. Please use only one Lara in level.");
                            continue;
                        }
                        else
                            laraPlaced = true;
                    }

                    Vector3 position = instance.Room.WorldPos + instance.Position;

                    // Split AI objects and normal objects
                    if (TrCatalog.IsMoveableAI(TRVersion.Game.TombEngine, wadMoveable.Id.TypeId))
                    {
                        // Box index data gets overwritten in runtime, but we write it for consistency
                        int xSector  = (int)Math.Floor(instance.Position.X / Level.SectorSizeUnit);
                        int zSector  = (int)Math.Floor(instance.Position.Z / Level.SectorSizeUnit);
                        var tempRoom = _tempRooms[instance.Room];
                        int boxIndex = tempRoom.Sectors[tempRoom.NumZSectors * xSector + zSector].BoxIndex;

                        _aiItems.Add(new TombEngineAiItem
                        {
                            X = (int)Math.Round(position.X),
                            Y = (int)-Math.Round(position.Y),
                            Z = (int)Math.Round(position.Z),
                            ObjectID = checked((ushort)instance.WadObjectId.TypeId),
                            Room = (ushort)_roomRemapping[instance.Room],
                            Yaw = ToTrAngle(instance.RotationY),
                            Pitch = ToTrAngle(instance.RotationX),
                            Roll = ToTrAngle(-instance.Roll),
                            OCB = instance.Ocb,
                            BoxIndex = boxIndex,
                            Flags = (ushort)(instance.CodeBits << 1),
                            LuaName = instance.LuaName ?? string.Empty
                        });
                        _aiObjectsTable.Add(instance, _aiObjectsTable.Count);
                    }
                    else
                    {
                        int flags = (instance.CodeBits << 9) | (instance.ClearBody ? 0x80 : 0) | (instance.Invisible ? 0x100 : 0);

                        _items.Add(new TombEngineItem
                        {
                            X = (int)Math.Round(position.X),
                            Y = (int)-Math.Round(position.Y),
                            Z = (int)Math.Round(position.Z),
                            ObjectID = checked((ushort)instance.WadObjectId.TypeId),
                            Room = (short)_roomRemapping[instance.Room],
                            Yaw = ToTrAngle(instance.RotationY),
                            Pitch = ToTrAngle(instance.RotationX),
                            Roll = ToTrAngle(-instance.Roll),
                            Color = new Vector4(NormalizeColorRange(instance.Color), 1.0f),
                            OCB = instance.Ocb,
                            Flags = unchecked((ushort)flags),
                            LuaName = instance.LuaName ?? string.Empty
                        });
                        _moveablesTable.Add(instance, _moveablesTable.Count);
                    }
                }

            // Sort AI objects and put all LARA_START_POS objects (last AI object by ID) in front
            _aiItems = _aiItems.OrderByDescending(item => item.ObjectID).ThenBy(item => item.OCB).ToList();

            ReportProgress(45, "    Number of items: " + _items.Count);
            ReportProgress(45, "    Number of AI objects: " + _aiItems.Count);
        }

        private void CopyNodeScripts()
        {
            var missingFunctions = MissingNodeFunctions.Find(_level.Settings.AllEventSets);

            if (missingFunctions.Count > 0)
                _progressReporter.ReportWarn("No node catalog has these functions, which nodes of the level use: " + string.Join(", ", missingFunctions) + ". They will fail in the game. An extension that is not installed or not turned on may have them.");

            var scriptDirectory = Path.Combine(_level.Settings.MakeAbsolute(_level.Settings.GameDirectory), 
                                               ScriptingUtils.GameNodeScriptPath);

            if (!Directory.Exists(ScriptingUtils.NodeScriptPath))
            {
                _progressReporter.ReportWarn("Node script catalog was not found. Node scripts were not copied to game folder.");
                return;
            }

            if (!Directory.Exists(scriptDirectory))
            {
                Directory.CreateDirectory(scriptDirectory);
            }
            else
            {
                foreach (var file in Directory.GetFiles(scriptDirectory))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                    File.Delete(file);
                }
            }

            ReportProgress(99, "\nCopying node catalogs to level script folder...");

            foreach (var (src, name) in ScriptingUtils.GetNodeScripts())
            {
                // The catalogs were read when the editor started.
                if (!File.Exists(src))
                {
                    _progressReporter.ReportWarn("The node catalog " + src + " is not there any more. Its functions will fail in the game. Restart the editor after the files of an extension have changed.");
                    continue;
                }

                var dest = Path.Combine(scriptDirectory, name);

                if (File.Exists(dest))
                    File.SetAttributes(dest, FileAttributes.Normal);

                File.Copy(src, dest, true);
            }
        }

        private void BuildLuaPropertyScript()
        {
            var gameVersion = _level.Settings.GameVersion;

            var globalMovProps = new Dictionary<string, LuaPropertyContainer>();
            var globalStaticProps = new Dictionary<uint, LuaPropertyContainer>();

            // Level 1: Global properties.

            foreach (var wadRef in _level.Settings.Wads)
            {
                if (wadRef.Wad == null)
                    continue;

                foreach (var mov in wadRef.Wad.Moveables)
                {
                    string slotName = TrCatalog.GetMoveableName(gameVersion, mov.Key.TypeId);
                    if (string.IsNullOrEmpty(slotName))
                        continue;

                    // 1) Prefer properties from wad2.
                    if (mov.Value.LuaProperties != null && mov.Value.LuaProperties.HasProperties)
                    {
                        globalMovProps[slotName] = mov.Value.LuaProperties;
                        continue;
                    }

                    // 2) Fallback to catalog defaults (only if not already defined).
                    if (globalMovProps.ContainsKey(slotName))
                        continue;

                    var definitions = LuaPropertyCatalog.GetDefinitions(ObjectKind.Moveable, mov.Key.TypeId, TRVersion.Game.TombEngine);
                    if (definitions.Count == 0)
                        continue;

                    var container = new LuaPropertyContainer();
                    foreach (var def in definitions)
                        container.SetValue(def.InternalName, def.DefaultValue);

                    globalMovProps[slotName] = container;
                }

                foreach (var stat in wadRef.Wad.Statics)
                {
                    uint typeId = stat.Key.TypeId;

                    // 1) Prefer properties from wad2.
                    if (stat.Value.LuaProperties != null && stat.Value.LuaProperties.HasProperties)
                    {
                        globalStaticProps[typeId] = stat.Value.LuaProperties;
                        continue;
                    }

                    // 2) Fallback to catalog defaults (only if not already defined).
                    if (globalStaticProps.ContainsKey(typeId))
                        continue;

                    var definitions = LuaPropertyCatalog.GetDefinitions(ObjectKind.Static, typeId, TRVersion.Game.TombEngine);

                    if (definitions.Count == 0)
                        continue;

                    var container = new LuaPropertyContainer();
                    foreach (var def in definitions)
                        container.SetValue(def.InternalName, def.DefaultValue);

                    globalStaticProps[typeId] = container;
                }
            }

            // Level 2: Instance properties.

            var instanceMovProps = new Dictionary<string, LuaPropertyContainer>();
            var instanceStaticProps = new Dictionary<string, LuaPropertyContainer>();
            var materialProps = new Dictionary<string, LuaPropertyContainer>();

            foreach (var room in _level.ExistingRooms)
            {
                foreach (var obj in room.Objects)
                {
                    if (obj is MoveableInstance mov && _level.Settings.WadTryGetMoveable(mov.WadObjectId) != null &&
                        mov.LuaProperties?.HasProperties == true && !string.IsNullOrEmpty(mov.LuaName))
                    {
                        instanceMovProps[mov.LuaName] = mov.LuaProperties;
                    }
                    else if (obj is StaticInstance stat && _level.Settings.WadTryGetStatic(stat.WadObjectId) != null &&
                        stat.LuaProperties?.HasProperties == true && !string.IsNullOrEmpty(stat.LuaName))
                    {
                        instanceStaticProps[stat.LuaName] = stat.LuaProperties;
                    }
                }
            }

            foreach (var material in _materialDictionary.Values.OrderBy(material => material.Name))
            {
                if (string.IsNullOrEmpty(material.Name))
                    continue;

                var container = new LuaPropertyContainer();
                for (int i = 0; i < MaterialData.PropertyCount; i++)
                {
                    var definition = material.GetPropertyDefinition(i);
                    if (definition == null || !definition.IsDefined || string.IsNullOrEmpty(definition.Name))
                        continue;

                    var value = material.Properties[i];
                    if (string.IsNullOrWhiteSpace(value))
                        value = MaterialCatalog.GetDefaultValue(definition);

                    container.SetValue(definition.Name, value);
                }

                if (container.HasProperties)
                    materialProps[material.Name] = container;
            }

            bool hasAnyProperties = globalMovProps.Count > 0 || globalStaticProps.Count > 0 ||
                instanceMovProps.Count > 0 || instanceStaticProps.Count > 0 || materialProps.Count > 0;

            if (!hasAnyProperties)
            {
                _luaPropertyScriptBlob = new KeyValuePair<int, string>(0, string.Empty);
                return;
            }

            _luaPropertyScriptBlob = LuaPropertyScriptBuilder.BuildFullPropertyScript(globalMovProps, globalStaticProps, instanceMovProps, instanceStaticProps, materialProps);
        }

        public bool CheckTombEngineVersion()
        {
            var path = _level.Settings.MakeAbsolute(_level.Settings.GameExecutableFilePath);

            if (!File.Exists(path))
            {
                _progressReporter.ReportWarn("Tomb Engine executable was not found in game directory.");
                return false;
            }

            var version = FileVersionInfo.GetVersionInfo(path);

            if (string.IsNullOrEmpty(version.ProductVersion))
            {
                _progressReporter.ReportWarn("Tomb Engine version is missing. Probably not a Tomb Engine executable?");
                return false;
            }

            var engineVersion = new Version(version.ProductMajorPart, version.ProductMinorPart,
                                            version.ProductBuildPart, version.ProductPrivatePart);

            _progressReporter.ReportInfo("Target Tomb Engine version is " + engineVersion);

            engineVersion = new Version(version.ProductMajorPart, version.ProductMinorPart,
                                        version.ProductBuildPart);

            var editorInfo = FileVersionInfo.GetVersionInfo(Assembly.GetExecutingAssembly().Location);
            var editorVersion = new Version(editorInfo.ProductMajorPart, editorInfo.ProductMinorPart,
                                            editorInfo.ProductBuildPart);

            int comparison = engineVersion.CompareTo(editorVersion);

            if (comparison > 0)
            {
                _progressReporter.ReportWarn("Tomb Engine version is higher than this Tomb Editor version. Please update Tomb Editor.");
                return false;
            }
            else if (comparison < 0)
            {
                _progressReporter.ReportWarn("Tomb Engine version is lower than this Tomb Editor version. Please update your project to the latest Tomb Engine version.");
                return false;
            }

            return true;
        }
    }
}
