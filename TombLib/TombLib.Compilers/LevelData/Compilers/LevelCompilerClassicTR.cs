using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using TombLib.LevelData.Compilers.Objects;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers
{
    public sealed partial class LevelCompilerClassicTR : LevelCompiler
    {
        private Room[] _sortedRooms;
        private readonly Dictionary<Room, tr_room> _tempRooms = new Dictionary<Room, tr_room>(ReferenceEqualityComparer.Instance);

        private bool _supportsTRNGPlugins = false;
        private readonly Dictionary<ushort, string> _plugins = new();
        private readonly ScriptIdTable<IHasScriptID> _scriptingIdsTable;
        private byte[] _texture32Data;
        private readonly List<ushort> _floorData = new List<ushort>();
        private readonly List<byte> _pluginFloorData = new List<byte>();
        private readonly List<tr_mesh> _meshes = new List<tr_mesh>();
        private readonly List<uint> _meshPointers = new List<uint>();
        private readonly List<tr_animation> _animations = new List<tr_animation>();
        private readonly List<tr_state_change> _stateChanges = new List<tr_state_change>();
        private readonly List<tr_anim_dispatch> _animDispatches = new List<tr_anim_dispatch>();
        private readonly List<short> _animCommands = new List<short>();
        private readonly List<int> _meshTrees = new List<int>();
        private readonly List<short> _frames = new List<short>();
        private List<tr_moveable> _moveables = new List<tr_moveable>();
        private readonly List<tr_staticmesh> _staticMeshes = new List<tr_staticmesh>();

        private List<tr_sprite_texture> _spriteTextures = new List<tr_sprite_texture>();
        private List<tr_sprite_sequence> _spriteSequences = new List<tr_sprite_sequence>();
        private readonly List<tr_camera> _cameras = new List<tr_camera>();
        private readonly List<tr4_flyby_camera> _flyByCameras = new List<tr4_flyby_camera>();
        private readonly List<tr_sound_source> _soundSources = new List<tr_sound_source>();
        private tr_box[] _boxes = new tr_box[0];
        private ushort[] _overlaps = new ushort[0];
        private tr_zone[] _zones = new tr_zone[0];

        private readonly List<tr_item> _items = new List<tr_item>();
        private List<tr_ai_item> _aiItems = new List<tr_ai_item>();

        private Util.TexInfoManager _textureInfoManager;

        // Temporary dictionaries for mapping editor IDs to level IDs
        private Dictionary<MoveableInstance, int> _moveablesTable;
        private Dictionary<MoveableInstance, int> _aiObjectsTable;
        private CameraTables _cameraTables;
        private Dictionary<StaticInstance, int> _staticsTable;

        // Collected game limits
        private Dictionary<Limit, int> _limits;

        // What the level file can hold, and how it holds it. What TRX adds to its game is not in the file.
        private readonly EngineSpec _fileEngine;
        private readonly ClassicFileFormat _format;

        public LevelCompilerClassicTR(Level level, string dest, IProgressReporter progressReporter)
            : base(level, dest, progressReporter)
        {
            _scriptingIdsTable = level.GlobalScriptingIdsTable.Clone();

            EngineSpec engine = level.Settings.Engine;
            _fileEngine = engine.LevelFileEngine;
            _format = ClassicFileFormat.Of(engine.Version);

            _limits = new Dictionary<Limit, int>();
            foreach (Limit limit in Enum.GetValues(typeof(Limit)))
                _limits.Add(limit, engine.LimitOf(limit));
        }

        public override CompilerStatistics CompileLevel(CancellationToken cancelToken)
        {
            string ngVersion = null;

            if (_format.IsTrng)
            {
                ngVersion = NgHeaderVersion.Fixed(_level.Settings.GameVersion) ?? DetectTRNGVersion();
                _supportsTRNGPlugins = NgHeaderVersion.SupportsPlugins(new Version(ngVersion));
            }

            ReportProgress(0, "Tomb Raider Level Compiler");

            if (_level.Settings.Wads.All(wad => wad.Wad == null))
                throw new NotSupportedException("A wad must be loaded to compile the final level.");

            _textureInfoManager = new Util.TexInfoManager(_level, _progressReporter, _limits[Limit.TexPageSize]);
            cancelToken.ThrowIfCancellationRequested();
            // Try to shuffle rooms to accomodate for more vertically connected ones
            _sortedRooms = _level.GetRearrangedRooms(_progressReporter);

            // Write plugins if TRNG is detected
            if (_supportsTRNGPlugins)
                WritePlugins();

            // Prepare level data
            ConvertWad2DataToTrData(_level);
            BuildRooms();
            cancelToken.ThrowIfCancellationRequested();

            // Compile textures
            ReportProgress(30, "Packing textures");
            _textureInfoManager.LayOutAllData(_level.Settings.GameVersion);

            ReportProgress(35, "   Number of TexInfos: " + _textureInfoManager.TexInfoCount);
            ReportProgress(35, "   Number of anim texture sequences: " + _textureInfoManager.AnimatedTextures.Count);

            int texInfoLimit = _limits[Limit.TexInfos];

            if (_textureInfoManager.TexInfoCount > texInfoLimit)
                _progressReporter.ReportWarn("TexInfo number overflow, maximum is " + texInfoLimit + ". Please reduce level complexity.");

            cancelToken.ThrowIfCancellationRequested();

            BuildPathFindingData();
            PrepareSoundSources();
            PrepareItems();
            BuildCamerasAndSinks();
            BuildFloorData();
            cancelToken.ThrowIfCancellationRequested();

            // Combine the texture data collected
            var pageCount = PrepareTextures();

            int texPageLimit = _limits[Limit.TexPages];

            if (pageCount > texPageLimit)
                _progressReporter.ReportWarn("Level has " + pageCount + " texture pages, while limit is " + texPageLimit + ". Use less textures, reduce padding or turn on aggressive texture packing in level settings.");

            _progressReporter.ReportInfo("\nWriting level file...\n");

            //Write the level
            switch (_level.Settings.GameVersion)
            {
                case TRVersion.Game.TR1:
                     WriteLevelTr1();
                     break;
                case TRVersion.Game.TR2:
                     WriteLevelTr2();
                     break;
                 case TRVersion.Game.TR3:
                     WriteLevelTr3();
                     break;
                case TRVersion.Game.TR4:
                    WriteLevelTr4();
                    break;
                case TRVersion.Game.TRNG:
                case TRVersion.Game.TRNGCE:
                    WriteLevelTr4(ngVersion);
                    break;
                case TRVersion.Game.TR5:
                    WriteLevelTr5();
                    break;
                case TRVersion.Game.TR1X or TRVersion.Game.TR2X or TRVersion.Game.TR3X:
                    WriteLevelTrx();
                    break;
                default:
                    throw new NotImplementedException("The selected game engine is not supported yet");
            }

            cancelToken.ThrowIfCancellationRequested();

            // Needed to make decision about backup (delete or restore)
            _compiledSuccessfully = true;

            _progressReporter.ReportInfo("\nOutput file: " + _finalDest);

            // Return statistics
            return new CompilerStatistics
            {
                BoxCount = _boxes.Length,
                OverlapCount = _overlaps.Length,
                ObjectTextureCount = _textureInfoManager.TexInfoCount,
            };
        }

        private void WritePlugins()
        {
            ReportProgress(1, "Writing plugins");

            foreach (KeyValuePair<ushort, TriggerParameterUshort> plugin in _level.Settings.GetPluginRange())
            {
                _plugins.Add(plugin.Key, plugin.Value.Name);
                _progressReporter.ReportInfo("Plugin: " + plugin.Value.Name + " with ID " + plugin.Key);
            }
        }

        private void PrepareSoundSources()
        {
            ReportProgress(40, "Building sound sources");

            foreach (SoundSourceInstance instance in SoundSources.Collect(_sortedRooms.Where(room => room != null), _level.Settings, _progressReporter))
            {
                EnginePosition position = EnginePosition.Of(instance);

                _soundSources.Add(new tr_sound_source
                {
                    X = position.X,
                    Y = position.Y,
                    Z = position.Z,
                    SoundID = (ushort)instance.SoundId,
                    Flags = SoundSourceFlags(SoundSources.PlaysIn(instance))
                });
            }

            ReportProgress(41, "    Number of sound sources: " + _soundSources.Count);
        }

        private static ushort SoundSourceFlags(SoundSourceRooms rooms)
            => rooms switch
            {
                SoundSourceRooms.Base => 0x80,
                SoundSourceRooms.Alternate => 0x40,
                SoundSourceRooms.Both => 0xC0,
                _ => 0
            };

        private void BuildCamerasAndSinks()
        {
            ReportProgress(46, "Building cameras and sinks");

            _cameraTables = CameraTables.Collect(_sortedRooms.Where(room => room != null), ObjectTableRules.Classic);

            foreach (CameraInstance instance in _cameraTables.Cameras.Keys)
            {
                EnginePosition position = EnginePosition.Of(instance);

                _cameras.Add(new tr_camera
                {
                    X = position.X,
                    Y = position.Y,
                    Z = position.Z,
                    Room = (short)_roomRemapping[instance.Room],
                    Flags = CameraFlags(instance)
                });
            }

            // The sinks follow the cameras in the same list: the room field holds the strength and the flags the box of the sink.
            foreach (SinkInstance instance in _cameraTables.Sinks.Keys)
            {
                VectorInt2 sector = CameraTables.SectorOf(instance);
                tr_room tempRoom = _tempRooms[instance.Room];
                EnginePosition position = EnginePosition.Of(instance);

                ushort boxIndex;
                if (_format.SharesBoxWithFootStepSound)
                    boxIndex = (ushort)((tempRoom.Sectors[tempRoom.NumZSectors * sector.X + sector.Y].BoxIndex & 0x7FF0) >> 4);
                else
                    boxIndex = tempRoom.Sectors[tempRoom.NumZSectors * sector.X + sector.Y].BoxIndex;

                _cameras.Add(new tr_camera
                {
                    X = position.X,
                    Y = position.Y,
                    Z = position.Z,
                    Room = instance.Strength,
                    Flags = boxIndex
                });
            }

            foreach (FlybyCameraInstance instance in _cameraTables.FlybyCameras.Keys)
            {
                FlybyCameraEntry entry = FlybyCameraEntry.Of(instance, _roomRemapping[instance.Room]);

                _flyByCameras.Add(new tr4_flyby_camera
                {
                    X = entry.Position.X,
                    Y = entry.Position.Y,
                    Z = entry.Position.Z,
                    Room = entry.Room,
                    FOV = entry.Fov,
                    Roll = entry.Roll,
                    Timer = entry.Timer,
                    Speed = entry.Speed,
                    Sequence = (byte)entry.Sequence,
                    Index = (byte)entry.Number,
                    Flags = entry.Flags,
                    DirectionX = entry.Target.X,
                    DirectionY = entry.Target.Y,
                    DirectionZ = entry.Target.Z
                });
            }

            _flyByCameras.Sort(new tr4_flyby_camera.ComparerFlyBy());
            FlybyCameraEntry.ReportDuplicates(_flyByCameras.Select(camera => ((int)camera.Sequence, (int)camera.Index)), _progressReporter);

            ReportProgress(47, "    Number of cameras: " + _cameraTables.Cameras.Count);
            ReportProgress(47, "    Number of flyby cameras: " + _flyByCameras.Count);
            ReportProgress(47, "    Number of sinks: " + _cameraTables.Sinks.Count);
        }

        // A sniper camera is locked and has no glide out; the others are locked or not and may glide out.
        private static ushort CameraFlags(CameraInstance instance)
        {
            if (instance.CameraMode == CameraInstanceMode.Sniper)
                return 0x3;

            ushort flags = 0x0;

            if (instance.CameraMode == CameraInstanceMode.Locked)
                flags = 0x1;

            if (instance.GlideOut)
                flags |= 0x4;

            return flags;
        }

        private static tr_room_sector GetSector(tr_room room, int x, int z)
        {
            return room.Sectors[room.NumZSectors * x + z];
        }

        private static void SaveSector(tr_room room, int x, int z, tr_room_sector sector)
        {
            room.Sectors[room.NumZSectors * x + z] = sector;
        }

        private void PrepareItems()
        {
            ReportProgress(42, "Building items table");

            _moveablesTable = new Dictionary<MoveableInstance, int>(ReferenceEqualityComparer.Instance);
            _aiObjectsTable = new Dictionary<MoveableInstance, int>(ReferenceEqualityComparer.Instance);

            bool laraPlaced = false;

            MissingStatics.Report(_level.Settings, _sortedRooms.Where(room => room != null), _progressReporter);

            foreach (var room in _sortedRooms.Where(room => room != null))
                foreach (var instance in room.Objects.OfType<MoveableInstance>())
                {
                    var wadMoveable = _level.Settings.WadTryGetMoveable(instance.WadObjectId);
                    if (wadMoveable == null)
                    {
                        _progressReporter.ReportWarn("Moveable '" + instance + "' was not included in the level because it is missing the *.wad file.");
                        continue;
                    }

                    // Keep track on Lara count, since more than 1 Lara causes engine to crash.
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
                    double angle = Math.Round(instance.RotationY * (65536.0 / 360.0));
                    ushort angleInt = unchecked((ushort)Math.Max(0, Math.Min(ushort.MaxValue, angle)));

                    // Split AI objects and normal objects where the engine has a list for them
                    if (_fileEngine.Objects.HasAiObjects && TrCatalog.IsMoveableAI(_level.Settings.GameVersion, wadMoveable.Id.TypeId))
                    {
                        _aiItems.Add(new tr_ai_item
                        {
                            X = (int)Math.Round(position.X),
                            Y = (int)-Math.Round(position.Y),
                            Z = (int)Math.Round(position.Z),
                            ObjectID = checked((ushort)instance.WadObjectId.TypeId),
                            Room = (ushort)_roomRemapping[instance.Room],
                            Angle = angleInt,
                            OCB = instance.Ocb,
                            Flags = (ushort)(instance.CodeBits << 1)
                        });
                        _aiObjectsTable.Add(instance, _aiObjectsTable.Count);
                    }
                    else
                    {
                        int flags = (instance.CodeBits << 9) | (instance.ClearBody ? 0x80 : 0) | (instance.Invisible ? 0x100 : 0);

                        var instanceColor = instance.Color;

                        // HACK: in TR3+, moveables have RGB components swapped to BGR
                        if (_format.SwapsMoveableColor)
                            instanceColor = new Vector3(instance.Color.Z, instance.Color.Y, instance.Color.X);

                        // HACK: original tom2pc/winroomedit compiler forced tint to be reset to 1.0f in case
                        // it is applied to moveable objects with non-static lighting.
                        if (!instance.CanBeColored())
                            instanceColor = Vector3.One;

                        // Calculate TR color
                        ushort color = instanceColor.Equals(Vector3.One) ? (ushort)0xFFFF : PackLightColor(instanceColor, _level.Settings).Item2;

                        // Substitute ID is needed to convert visible menu items to pick-up sprites in TR1-2
                        var realID = TrCatalog.GetSubstituteID(_level.Settings.GameVersion, instance.WadObjectId.TypeId);

                        _items.Add(new tr_item
                        {
                            X = (int)Math.Round(position.X),
                            Y = (int)-Math.Round(position.Y),
                            Z = (int)Math.Round(position.Z),
                            ObjectID = checked((ushort)realID),
                            Room = (short)_roomRemapping[instance.Room],
                            Angle = angleInt,
                            Intensity1 = color,
                            Ocb = _fileEngine.Objects.HasMoveableOcb ? instance.Ocb : unchecked((short)color),
                            Flags = unchecked((ushort)flags)
                        });
                        _moveablesTable.Add(instance, _moveablesTable.Count);
                    }
                }

            // Sort AI objects and put all LARA_START_POS objects (last AI object by ID) in front
            if (_fileEngine.Objects.HasAiObjects)
            {
                _aiItems = _aiItems.OrderByDescending(item => item.ObjectID).ThenBy(item => item.OCB).ToList();
                ReportProgress(45, "    Number of AI objects: " + _aiItems.Count);
            }

            ReportProgress(45, "    Number of items: " + _items.Count);

            int maxSafeItemCount = _limits[Limit.ItemSafeCount];
            int maxItemCount     = _limits[Limit.ItemMaxCount];

            if (_items.Count >= maxItemCount)
                _progressReporter.ReportWarn("Level has more than " + maxItemCount + " moveables. This may lead to crash.");

            if (_items.Count >= maxSafeItemCount)
                _progressReporter.ReportWarn("Moveable count is beyond " + maxSafeItemCount + ", which may lead to savegame handling issues.");
        }

        public string DetectTRNGVersion()
        {
            var buffer = PathC.GetDirectoryNameTry(_level.Settings.MakeAbsolute(_level.Settings.GameExecutableFilePath)) + "\\" + NgHeaderVersion.TrngLibraryFileName;
            if (File.Exists(buffer))
            {
                buffer = (FileVersionInfo.GetVersionInfo(buffer)).ProductVersion.Replace(",", ".").Replace(" ", string.Empty);
                _progressReporter.ReportInfo("TRNG found, version is " + buffer);
            }
            else
            {
                buffer = NgHeaderVersion.TrngFallback;
                _progressReporter.ReportWarn(NgHeaderVersion.TrngLibraryFileName + " wasn't found in game directory. Probably you're using TRNG target on vanilla TR4/TRLE?");
            }

            return buffer;
        }

        public List<tr_cinematicFrame> GetCinematicFrames()
        {
            var result = new List<tr_cinematicFrame>();

            // The flybys that the file cannot hold travel beside it.
            if (_level.Settings.Engine.Cameras.HasFlybys(_level.Settings) && !_fileEngine.Cameras.HasFlybys(_level.Settings))
                return result;

            var allObjects = _level.GetAllObjects().OfType<PositionBasedObjectInstance>().ToList();
            if (allObjects.Count == 0)
                return result;

            var allFlybys = allObjects.OfType<FlybyCameraInstance>().OrderBy(f => f.Sequence).ThenBy(f => f.Number).ToList();
            if (allFlybys.Count == 0)
                return result;

            var lara = _level.Settings.WadTryGetMoveable(WadMoveableId.Lara);
            if (lara == null)
                return result;

            var laraItem = allObjects.FirstOrDefault(obj => obj is ItemInstance &&
                                    ((ItemInstance)obj).ItemType == new ItemType(WadMoveableId.Lara));
            if (laraItem == null)
                return result;

            var origin = laraItem.WorldPosition;
            var rotationOffset = -(laraItem as IRotateableY).RotationY * Math.PI / 180.0f;
            var sin = (float)Math.Sin(-rotationOffset);
            var cos = (float)Math.Cos(-rotationOffset);

            var groups = allFlybys.GroupBy(f => f.Sequence).ToList();

            _progressReporter.ReportInfo("Converting " + groups.Count + " flyby sequence" + (groups.Count == 1 ? "" : "s") + " to cinematic frames");

            foreach (var flybys in groups)
            {
                var settings = flybys.Select(f => new Vector3(f.Roll, f.Fov, f.Speed)).ToList();

                var positions = flybys.Select(f =>
                {
                    var distance = f.WorldPosition - laraItem.WorldPosition;
                    var x = distance.X * cos - distance.Z * sin + laraItem.WorldPosition.X;
                    var z = distance.X * sin + distance.Z * cos + laraItem.WorldPosition.Z;

                    return new Vector3(x, f.WorldPosition.Y, z);
                }
                ).ToList();

                var targets = flybys.Select(f =>
                {
                    var mxR = Matrix4x4.CreateFromYawPitchRoll(f.GetRotationYRadians(), -f.GetRotationXRadians(), f.GetRotationRollRadians());
                    var mxT = Matrix4x4.CreateTranslation(0, 0, Level.SectorSizeUnit);
                    var trans = f.WorldPosition + (mxT * mxR).Translation;

                    var distance = trans - laraItem.WorldPosition;
                    var x = distance.X * cos - distance.Z * sin + laraItem.WorldPosition.X;
                    var z = distance.X * sin + distance.Z * cos + laraItem.WorldPosition.Z;

                    return new Vector3(x , trans.Y, z);
                }
                ).ToList();

                const float minFlybySpeed = 0.01f;
                const float maxFlybySpeed = 100.0f;
                const float framesPerUnit = 60.0f;

                var grain = (int)Math.Round((framesPerUnit / minFlybySpeed)) * positions.Count;

                var cPositions = Spline.Calculate(positions, grain);
                var cTargets   = Spline.Calculate(targets,   grain);
                var cSettings  = Spline.Calculate(settings,  grain);

                var currentCamera = 0;
                for (float pos = 0.0f; ;)
                {
                    var i = (int)Math.Round(pos);
                    if (i >= cPositions.Count)
                        break;

                    var frame = new tr_cinematicFrame()
                    {
                        TargetX = (short) (cTargets[i].X   - origin.X),
                        TargetY = (short)-(cTargets[i].Y   - origin.Y),
                        TargetZ = (short) (cTargets[i].Z   - origin.Z),
                        PosX    = (short) (cPositions[i].X - origin.X),
                        PosY    = (short)-(cPositions[i].Y - origin.Y),
                        PosZ    = (short) (cPositions[i].Z - origin.Z),
                        Fov     = (ushort)(cSettings[i].Y * 100),
                        Roll    = (ushort)Math.Max(0, Math.Min(ushort.MaxValue,
                                          Math.Round((cSettings[i].X) * (65536.0 / 360.0))))
                    };

                    var nextCamera = MathC.Clamp(i / (grain / positions.Count), 0, positions.Count - 1);
                    if (nextCamera > currentCamera)
                    {
                        var flyby = flybys.ElementAt(nextCamera);
                        if (flyby.Timer > 0)
                            for (int t = 0; t < flyby.Timer; t++)
                                result.Add(frame);

                        currentCamera = nextCamera;
                    }

                    result.Add(frame);
                    pos += MathC.Clamp(cSettings[i].Z, minFlybySpeed, maxFlybySpeed) * maxFlybySpeed;
                }
            }

            _progressReporter.ReportInfo("    Num cinematic frames: " + result.Count);

            return result;
        }
    }
}
