using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TombLib.IO;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers
{
    public sealed partial class LevelCompilerClassicTR
    {
        // The number of animated texture sequences that the header has settings for
        private const int _ngAnimatedRangeCount = 40;

        private Dictionary<ushort, ushort> _remappedTiles;

        private void WriteNgHeader(BinaryWriterEx writer, string ngVersion)
        {
            CollectNgRemappedTiles();

            var ngleStartSignature = Encoding.ASCII.GetBytes("NG");
            var endSignature = Encoding.ASCII.GetBytes("NGLE");
            var startOffset = writer.BaseStream.Position;

            // Write start signature
            writer.Write(ngleStartSignature);

            // Write chunks
            WriteNgChunkExtraRoomFlags(writer);
            WriteNgChunkStaticsTable(writer);
            WriteNgChunkAnimatedTextures(writer);
            WriteNgChunkMoveablesTable(writer);
            WriteNgChunkTexPartial(writer);

            if (_supportsTRNGPlugins)
            {
                WriteNgChunkPluginsNames(writer);
                WriteNgChunkIdFloorTable(writer);
            }

            WriteNgChunkLevelFlags(writer);
            WriteNgChunkRemapRooms(writer);
            WriteNgChunkTomVersion(writer, ngVersion);
            WriteNgChunkRemappedTails(writer);
            WriteNgChunkLevelVersion(writer, ngVersion);

            // Write end signature

            writer.Write((int)0);
            writer.Write(endSignature);
            writer.Write((int)(writer.BaseStream.Position + 4 - startOffset));
        }

        private void CollectNgRemappedTiles()
        {
            _remappedTiles = new Dictionary<ushort, ushort>();

            foreach (var set in _textureInfoManager.AnimatedTextures)
            {
                foreach (var frame in set.Value)
                    if (!_remappedTiles.ContainsKey(frame))
                        _remappedTiles.Add(frame, (ushort)_level.Settings.AnimatedTextureSets.IndexOf(set.Key));
            }
        }

        private void WriteNgChunkAnimatedTextures(BinaryWriter writer)
        {
            var startOfChunk = writer.BaseStream.Position;

            if (_textureInfoManager.AnimatedTextures.Count > _ngAnimatedRangeCount)
            {
                _progressReporter.ReportWarn("Level has " + _textureInfoManager.AnimatedTextures.Count + " animated texture sequences, but TRNG has settings for " + _ngAnimatedRangeCount
                    + " only. The others may not play at their own speed. Every part of an animated texture that a group texturing tool made counts as a sequence.");
            }

            writer.Write((ushort)0);
            writer.Write((ushort)0x8002);

            // Count number of textures with UVRotate
            writer.Write((byte)0x01);
            writer.Write(checked((byte)_textureInfoManager.UvRotateCount));
            writer.Write((short)_textureInfoManager.AnimatedTextures.Count);

            // Array VetInfoRangeAnim
            for (var i = 0; i < _ngAnimatedRangeCount; i++)
            {
                if (i >= _textureInfoManager.AnimatedTextures.Count)
                    writer.Write((short)0);
                else
                {
                    var param = (ushort)0;
                    var set = _textureInfoManager.AnimatedTextures[i].Key;

                    switch (set.AnimationType)
                    {
                        case AnimatedTextureAnimationType.Frames:
                            param |= (ushort)MathC.Clamp(Math.Round(1000.0f / (set.Fps == 0 ? 16 : set.Fps)), 0, 0x1fff);
                            break;
                        case AnimatedTextureAnimationType.PFrames:
                            param = 0x4000;
                            break;
                        case AnimatedTextureAnimationType.UVRotate:
                            param = 0x8000;
                            param |= (ushort)(set.Fps > 31 ? 0 : (int)MathC.Clamp(Math.Round(set.Fps), 0, 0x1F) << 8); // 0 means 'MAX FPS'
                            param |= (ushort)(set.UvRotate & 0x00FF);
                            break;
                        case AnimatedTextureAnimationType.RiverRotate:
                            param = 0xA000;
                            param |= (ushort)(set.Fps > 31 ? 0 : (int)MathC.Clamp(Math.Round(set.Fps), 0, 0x1F) << 8); // 0 means 'MAX FPS'
                            param |= (ushort)(set.UvRotate & 0x00FF);
                            break;
                        case AnimatedTextureAnimationType.HalfRotate:
                            param = 0xC000;
                            param |= (ushort)(set.Fps > 31 ? 0 : (int)MathC.Clamp(Math.Round(set.Fps), 0, 0x1F) << 8); // 0 means 'MAX FPS'
                            param |= (ushort)(set.UvRotate & 0x00FF);
                            break;
                        default:
                            throw new NotSupportedException("Unsupported NG animation type encountered.");
                    }

                    writer.Write(param);
                }
            }

            // Array VetFromTex
            for (var i = 0; i < _ngAnimatedRangeCount; i++)
            {
                if (i >= _textureInfoManager.AnimatedTextures.Count)
                    writer.Write((short)0);
                else
                {
                    var set = _textureInfoManager.AnimatedTextures[i];
                    writer.Write(_remappedTiles[set.Value.First()]);
                }
            }

            // Array VetToTex
            for (var i = 0; i < _ngAnimatedRangeCount; i++)
            {
                if (i >= _textureInfoManager.AnimatedTextures.Count)
                    writer.Write((short)0);
                else
                {
                    var set = _textureInfoManager.AnimatedTextures[i];
                    writer.Write(_remappedTiles[set.Value.Last()]);
                }
            }

            var sizeDefault = (short)64;
            writer.Write(sizeDefault);

            var endOfChunk = writer.BaseStream.Position;
            var numWords = (endOfChunk - startOfChunk) / 2;
            writer.Seek((int)startOfChunk, SeekOrigin.Begin);
            writer.Write((ushort)numWords);
            writer.Seek((int)endOfChunk, SeekOrigin.Begin);
        }

        private void WriteNgChunkRemapRooms(BinaryWriter writer)
        {
            writer.Write((ushort)(2 + _sortedRooms.Length));
            writer.Write((ushort)0x8037);

            for (var i = 0; i < _sortedRooms.Length; i++)
            {
                if (_sortedRooms[i] == null)
                    writer.Write((short)-1);
                else
                    writer.Write((short)_roomRemapping[_sortedRooms[i]]);
            }
        }

        private void WriteNgChunkExtraRoomFlags(BinaryWriter writer)
        {
            writer.Write((ushort)(3 + _roomUnmapping.Count * 4));
            writer.Write((ushort)0x8009);

            writer.Write((ushort)_roomUnmapping.Count);
            for (var i = 0; i < _roomUnmapping.Count; i++)
            {
                Room room = _roomUnmapping[i];
                var buffer = new byte[] { room.Properties.TypeStrength, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
                writer.Write(buffer);
            }
        }

        private void WriteNgChunkLevelVersion(BinaryWriter writer, string version)
        {
            var buffer = new byte[] { 0x07, 0x00, 0x24, 0x80 };
            writer.Write(buffer);
            WriteNgVersion(writer, version);
        }

        private void WriteNgChunkTomVersion(BinaryWriter writer, string version)
        {
            var buffer = new byte[] { 0x07, 0x00, 0x25, 0x80 };
            writer.Write(buffer);
            WriteNgVersion(writer, version);
        }

        private void WriteNgChunkPluginsNames(BinaryWriterEx writer)
        {
            writer.Write((ushort)(3 + ((_plugins.Count - 1) * 44)));
            writer.Write((ushort)0x8047);
            writer.Write((ushort)(_plugins.Count - 1));

            foreach (KeyValuePair<ushort, string> plugin in _plugins.Skip(1)) // Skip Tomb_NextGeneration
            {
                var record = new PluginRecord
                {
                    PluginId = plugin.Key,
                    Name = plugin.Value,
                    Usages = (uint)_pluginFloorData.Count(x => x == plugin.Key)
                };

                writer.WriteBlock(record);
            }
        }

        private void WriteNgChunkTexPartial(BinaryWriter writer)
        {
            var buffer = new byte[] { 0x03, 0x00, 0x17, 0x80, 0x00, 0x00 };
            writer.Write(buffer);
        }

        private void WriteNgChunkRemappedTails(BinaryWriter writer)
        {
            // Do not write remapped tails chunk if there's no anim textures
            if (_textureInfoManager.AnimatedTextures.Count < 1)
                return;

            // In theory we should remap tiles from TGA but it's impossible with TE
            // But writing fake remappings seems to make UVRotate textures finally working
            var startOfChunk = writer.BaseStream.Position;

            writer.Write((ushort)0);
            writer.Write((ushort)0x8018);

            writer.Write((ushort)_remappedTiles.Count);
            foreach (ushort textureId in _remappedTiles.Keys.ToArray())
            {
                writer.Write((ushort)_remappedTiles[textureId]);
                writer.Write((ushort)textureId);
            }

            var endOfChunk = writer.BaseStream.Position;
            var numWords = (endOfChunk - startOfChunk) / 2;
            writer.Seek((int)startOfChunk, SeekOrigin.Begin);
            writer.Write((ushort)numWords);
            writer.Seek((int)endOfChunk, SeekOrigin.Begin);
        }

        private void WriteNgChunkIdFloorTable(BinaryWriter writer)
        {
            int lastIndex = _pluginFloorData.FindLastIndex(entry => entry != 0);
            var pluginTable = new List<byte>(_pluginFloorData.Take(lastIndex + 1));

            if (pluginTable.Count % 2 == 1)
                pluginTable.Add(0);

            writer.Write((ushort)(3 + pluginTable.Count / 2));
            writer.Write((ushort)0x8048);
            writer.Write((ushort)pluginTable.Count);
            writer.Write(pluginTable.ToArray<byte>());
        }

        private void WriteNgChunkLevelFlags(BinaryWriter writer)
        {
            int flags = 0x01;
            if (_format.IsTrng)
                flags |= 0x02;
            var buffer = new byte[] { 0x04, 0x00, 0x0D, 0x80 };
            writer.Write(buffer);
            writer.Write(flags);
        }

        private void WriteNgChunkMoveablesTable(BinaryWriter writer)
        {
            writer.Write((ushort)(2 + _scriptingIdsTable.Length));
            writer.Write((ushort)0x8005);

            for (var i = 0; i < _scriptingIdsTable.Length; i++)
            {
                if (_scriptingIdsTable[i] == null)
                    writer.Write((short)-1);
                else
                {
                    var instance = _scriptingIdsTable[i];
                    if (instance is MoveableInstance && _moveablesTable.ContainsKey(instance as MoveableInstance))
                        writer.Write((short)_moveablesTable[instance as MoveableInstance]);
                    else if (instance is CameraInstance && _cameraTables.Cameras.ContainsKey(instance as CameraInstance))
                        writer.Write((short)_cameraTables.Cameras[instance as CameraInstance]);
                    else if (instance is SinkInstance && _cameraTables.Sinks.ContainsKey(instance as SinkInstance))
                        writer.Write((short)_cameraTables.Sinks[instance as SinkInstance]);
                    else if (instance is FlybyCameraInstance && _cameraTables.FlybyCameras.ContainsKey(instance as FlybyCameraInstance))
                        writer.Write((short)((instance as FlybyCameraInstance).Sequence));
                    else
                        writer.Write((short)-1);
                }
            }
        }

        private void WriteNgChunkStaticsTable(BinaryWriter writer)
        {
            writer.Write((ushort)(2 + _scriptingIdsTable.Length * 2));
            writer.Write((ushort)0x8021);

            for (var i = 0; i < _scriptingIdsTable.Length; i++)
            {
                if (_scriptingIdsTable[i] == null)
                {
                    writer.Write((short)0);
                    writer.Write((short)-1);
                }
                else
                {
                    var instance = _scriptingIdsTable[i];
                    if (instance is StaticInstance)
                    {
                        var staticMesh = instance as StaticInstance;
                        writer.Write((short)_sortedRooms.ReferenceIndexOf(staticMesh.Room));
                        writer.Write((short)_staticsTable[staticMesh]);
                    }
                    else
                    {
                        writer.Write((short)0);
                        writer.Write((short)-1);
                    }
                }
            }
        }

        private void WriteNgVersion(BinaryWriter writer, string version)
        {
            // Parse NGLE version string
            var verChunks = version.Split('.');

            for (int i = 0; i < 4; i++)
            {
                ushort number = 0;

                if (i < verChunks.Length)
                {
                    ushort.TryParse(verChunks[i], out number);
                }

                writer.Write(number);
            }

            writer.Write((ushort)0);
        }
    }
}
