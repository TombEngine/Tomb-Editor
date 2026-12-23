using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TombLib.IO;
using static TestSupport.Invariant;

namespace TestSupport;

/// <summary>
/// Renders the chunk tree of a file that <see cref="ChunkWriter"/> wrote (PRJ2, WAD2) as a readable text for a golden: one line per chunk with its id
/// and size, and a checksum of the bytes of every leaf, so a failing comparison says which chunk changed. The tree is walked with
/// <see cref="ChunkReader"/>, which reads the header and inflates a compressed file the way the loaders do.
/// </summary>
/// <remarks>
/// The format does not say which chunks hold other chunks. A chunk counts as a parent when its bytes end in a chunk stream of known ids: one or more
/// chunks whose ids are in the given set, then the end mark, ending exactly where the chunk ends. The bytes before that stream (the head, such as the
/// index of a room) get a checksum of their own. Any other chunk is a leaf, including a parent whose children have an id the set does not know.
/// The sizes and checksums are those of the inflated chunk stream, so they do not depend on the compressor.
/// </remarks>
public static class ChunkTreeDump
{
    private const string Indent = "  ";

    /// <summary>Renders the chunk tree of a file.</summary>
    /// <param name="file">The bytes of the file, header included.</param>
    /// <param name="magicNumber">The magic number at the start of the file.</param>
    /// <param name="knownIds">The ids of the format, such as <see cref="IdsOf"/> gives; only chunks with these ids are taken for children.</param>
    /// <param name="maxDepth">The depth of the deepest chunks that are shown with their children (0 is the top level), or <see langword="null"/> for the whole tree; a deeper parent is a leaf.</param>
    public static string Create(byte[] file, byte[] magicNumber, IReadOnlySet<ChunkId> knownIds, int? maxDepth = null)
    {
        if (file.Length < magicNumber.Length + sizeof(uint))
            throw new ArgumentException("The file is shorter than the header of a chunk file.", nameof(file));

        bool compressed = (BitConverter.ToUInt32(file, magicNumber.Length) & 0x80000000u) != 0;
        using var reader = new ChunkReader(magicNumber, new MemoryStream(file, writable: false));
        var walk = new Walk(reader, knownIds, maxDepth);
        Stream stream = reader.Raw.BaseStream;
        long start = stream.Position;

        walk.Body.AppendLine("chunks magic=" + Encoding.ASCII.GetString(magicNumber) + " compressed=" + (compressed ? "yes" : "no")
            + " length=" + I(stream.Length - start));
        walk.ReadLevel(0);

        long end = stream.Position;
        walk.Body.AppendLine("end at=" + I(end - start) + (end == stream.Length ? string.Empty : " trailing=" + I(stream.Length - end)));

        return walk.Body.ToString();
    }

    /// <summary>Gets the chunk ids that a class of a format declares as public static fields, such as <c>Prj2Chunks</c> or <see cref="TombLib.Wad.Wad2Chunks"/>.</summary>
    /// <param name="chunksClass">The class that declares the ids.</param>
    public static IReadOnlySet<ChunkId> IdsOf(Type chunksClass)
        => chunksClass.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.FieldType == typeof(ChunkId))
            .Select(field => (ChunkId)field.GetValue(null)!)
            .ToHashSet();

    /// <summary>Gets where the children of a chunk start, or <see langword="null"/> when the chunk is a leaf.</summary>
    /// <param name="content">The bytes of the chunk.</param>
    /// <param name="knownIds">The ids that children may have.</param>
    private static int? FindChildren(byte[] content, IReadOnlySet<ChunkId> knownIds)
    {
        // A chunk stream ends with the end mark, a zero id length.
        if (content.Length == 0 || content[^1] != 0)
            return null;

        for (int head = 0; head < content.Length - 1; head++)
        {
            if (IsChunkStream(content, head, knownIds))
                return head;
        }

        return null;
    }

    /// <summary>Gets a value that says whether the bytes from an offset on are one or more chunks of known ids followed by the end mark, and nothing else.</summary>
    private static bool IsChunkStream(byte[] content, int offset, IReadOnlySet<ChunkId> knownIds)
    {
        int position = offset;
        int count = 0;

        while (TryReadLeb128(content, ref position, out long idLength))
        {
            if (idLength == 0)
                return count > 0 && position == content.Length;

            if (idLength < 0 || idLength > content.Length - position)
                return false;

            var id = new ChunkId(content.AsSpan(position, (int)idLength).ToArray());
            position += (int)idLength;

            if (!knownIds.Contains(id) || !TryReadLeb128(content, ref position, out long size) || size < 0 || size > content.Length - position)
                return false;

            position += (int)size;
            count++;
        }

        return false;
    }

    /// <summary>Reads a signed LEB128 number the way <see cref="LEB128.ReadLong"/> does, without reading past the end.</summary>
    private static bool TryReadLeb128(byte[] data, ref int position, out long value)
    {
        value = 0;
        int shift = 0;
        byte current;

        do
        {
            if (position >= data.Length || shift >= 64)
                return false;

            current = data[position++];
            value |= (long)(current & 0x7F) << shift;
            shift += 7;
        }
        while ((current & 0x80) != 0);

        if (shift < 64)
            value = (value << (64 - shift)) >> (64 - shift);

        return true;
    }

    private static string Name(ChunkId id)
    {
        var builder = new StringBuilder();

        foreach (char character in id.Name)
        {
            if (character is > ' ' and < '\u007F')
                builder.Append(character);
            else
                builder.Append("\\x").Append(((int)character).ToString("X2", CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }

    /// <summary>The state of one walk: the reader, the options and the text.</summary>
    private sealed class Walk(ChunkReader reader, IReadOnlySet<ChunkId> knownIds, int? maxDepth)
    {
        public StringBuilder Body { get; } = new();

        /// <summary>Reads the chunks of one stream, from the position of the reader up to and including its end mark.</summary>
        /// <param name="depth">The depth of the chunks of the stream.</param>
        public void ReadLevel(int depth)
        {
            reader.ReadChunks((id, size) =>
            {
                Stream stream = reader.Raw.BaseStream;
                long start = stream.Position;
                byte[] content = reader.Raw.ReadBytes(checked((int)size));
                int? head = depth < (maxDepth ?? int.MaxValue) ? FindChildren(content, knownIds) : null;
                string line = string.Concat(Enumerable.Repeat(Indent, depth)) + Name(id) + (knownIds.Contains(id) ? string.Empty : " unknown")
                    + " size=" + I(size);

                if (head is not int childrenStart)
                {
                    Body.AppendLine(line + " data=" + TextChecksum.Of(content));
                    return true;
                }

                Body.AppendLine(childrenStart == 0 ? line : line + " head=" + I(childrenStart) + " " + TextChecksum.Of(content[..childrenStart]));
                stream.Position = start + childrenStart;
                ReadLevel(depth + 1);
                return true;
            });
        }
    }
}
