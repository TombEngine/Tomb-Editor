using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TombLib.IO;
using TombLib.LevelData.Triggers;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers
{
    public sealed partial class LevelCompilerClassicTR
    {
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

            IReadOnlyList<AnimatedTextureSet> ranges = CollectNgAnimationRanges();

            writer.Write((ushort)0);
            writer.Write((ushort)0x8002);

            // The engine expects the sets that scroll first and finds each of them by its set number
            writer.Write((byte)0x01);
            writer.Write((byte)ranges.Count(set => set.IsUvRotate));
            writer.Write((short)ranges.Count);

            ushort[] setNumbers = [.. ranges.Select(set => (ushort)_level.Settings.AnimatedTextureSets.ReferenceIndexOf(set))];

            // Settings of each set, then the first and the last set number that they are for
            WriteNgAnimationRangeWords(writer, [.. ranges.Select(GetNgAnimationRangeSettings)]);
            WriteNgAnimationRangeWords(writer, setNumbers);
            WriteNgAnimationRangeWords(writer, setNumbers);

            var sizeDefault = (short)64;
            writer.Write(sizeDefault);

            var endOfChunk = writer.BaseStream.Position;
            var numWords = (endOfChunk - startOfChunk) / 2;
            writer.Seek((int)startOfChunk, SeekOrigin.Begin);
            writer.Write((ushort)numWords);
            writer.Seek((int)endOfChunk, SeekOrigin.Begin);
        }

        private IReadOnlyList<AnimatedTextureSet> CollectNgAnimationRanges()
        {
            var ranges = AnimationRanges.Of(_level.Settings).ToList();
            var used = _textureInfoManager.AnimatedTextures.Select(sequence => sequence.Key).ToHashSet<AnimatedTextureSet>(ReferenceEqualityComparer.Instance);

            if (used.Any(set => set.AnimationType == AnimatedTextureAnimationType.Video))
                throw new NotSupportedException("Unsupported NG animation type encountered.");

            if (ranges.Count > AnimationRanges.Capacity)
            {
                _progressReporter.ReportWarn("Level has " + ranges.Count + " animated texture sets, but TRNG has settings for " + AnimationRanges.Capacity
                    + " only. Sets that no face shows are left out first, then the last ones, which may not play at their own speed. The animation ranges in triggers may have other numbers.");

                for (int i = ranges.Count - 1; i >= 0 && ranges.Count > AnimationRanges.Capacity; i--)
                {
                    if (!used.Contains(ranges[i]))
                        ranges.RemoveAt(i);
                }
            }

            return [.. ranges.Take(AnimationRanges.Capacity)];
        }

        private static ushort GetNgAnimationRangeSettings(AnimatedTextureSet set)
        {
            // Zero frames per second mean the highest speed here
            int scrollSpeed = (set.Fps > 31 ? 0 : (int)MathC.Clamp(Math.Round(set.Fps), 0, 0x1F) << 8) | (set.UvRotate & 0x00FF);

            return set.AnimationType switch
            {
                AnimatedTextureAnimationType.Frames => (ushort)MathC.Clamp(Math.Round(1000.0f / (set.Fps == 0 ? 16 : set.Fps)), 0, 0x1fff),
                AnimatedTextureAnimationType.PFrames => 0x4000,
                AnimatedTextureAnimationType.UVRotate => (ushort)(0x8000 | scrollSpeed),
                AnimatedTextureAnimationType.RiverRotate => (ushort)(0xA000 | scrollSpeed),
                AnimatedTextureAnimationType.HalfRotate => (ushort)(0xC000 | scrollSpeed),
                _ => throw new ArgumentException("TRNG does not play sets of the type " + set.AnimationType + ".", nameof(set))
            };
        }

        private static void WriteNgAnimationRangeWords(BinaryWriter writer, IReadOnlyList<ushort> words)
        {
            for (int i = 0; i < AnimationRanges.Capacity; i++)
                writer.Write(i < words.Count ? words[i] : (ushort)0);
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
