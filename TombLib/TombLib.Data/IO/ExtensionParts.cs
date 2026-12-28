#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TombLib.IO;

/// <summary>
/// What the extensions keep in a level file or a wad file: the section of the file with one part for each of them. It does not change; a changed one takes its place.
/// </summary>
/// <remarks>
/// <para>
/// The section is a list of chunks with an end mark, as everything in these files. A part is a chunk with the id and the name of the extension, the version and the bytes, and what a later version adds comes after them.
/// </para>
/// <para>
/// Each part is written back with the very bytes that it was read with. So nothing is lost of an extension that is not there, of a chunk or a value that a later version of the programs added, and of what is damaged:
/// where the list cannot be read on, the rest of the section stays as it is behind the parts.
/// </para>
/// </remarks>
public sealed class ExtensionParts
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
    private static readonly byte[] s_partId = "ExtensionPart"u8.ToArray();

    private readonly IReadOnlyList<Entry> _entries;

    // The end mark of the list, or everything from the first chunk on that cannot be read.
    private readonly ArraySegment<byte> _rest;

    private ExtensionParts(IReadOnlyList<Entry> entries, ArraySegment<byte> rest)
    {
        _entries = entries;
        _rest = rest;
    }

    /// <summary>Gets the parts of a file that has none.</summary>
    public static ExtensionParts None { get; } = new([], new byte[] { 0 });

    /// <summary>Gets the parts that can be read.</summary>
    public IEnumerable<ExtensionPart> Parts => _entries.Select(static entry => entry.Part).OfType<ExtensionPart>();

    private bool IsEmpty => _entries.Count == 0 && _rest is [] or [0];

    /// <summary>Reads the section.</summary>
    /// <param name="chunkIO">The reader, at the content of the section.</param>
    /// <param name="size">The size of the content.</param>
    /// <returns>The parts.</returns>
    public static ExtensionParts Read(ChunkReader chunkIO, long size)
    {
        Stream stream = chunkIO.Raw.BaseStream;
        long left = stream.Length - stream.Position;

        // What comes before the section was read, and is not lost with a file that was cut off.
        if (size < 0 || size > left)
        {
            chunkIO.EndEarly();
            size = left;
        }

        return Parse(chunkIO.ReadChunkArrayOfBytes(checked((int)size)));
    }

    /// <summary>Writes the section, unless there is nothing in it.</summary>
    /// <param name="chunkIO">The writer, between two chunks of the file.</param>
    /// <param name="section">The chunk of the section, which each kind of file has its own one for.</param>
    public void Write(ChunkWriter chunkIO, ChunkId section)
    {
        if (IsEmpty)
            return;

        section.ToStream(chunkIO.Raw);
        LEB128.Write(chunkIO.Raw, _entries.Sum(static entry => (long)entry.Bytes.Count) + _rest.Count);

        foreach (ArraySegment<byte> bytes in _entries.Select(static entry => entry.Bytes).Append(_rest))
            chunkIO.Raw.Write(bytes.Array ?? [], bytes.Offset, bytes.Count);
    }

    /// <summary>Looks for the part of an extension.</summary>
    /// <param name="id">The id of the extension. Case does not count.</param>
    /// <returns>The part, or <see langword="null"/> when the extension keeps nothing.</returns>
    public ExtensionPart? Find(string id)
        => Parts.FirstOrDefault(part => IsOf(part, id));

    /// <summary>Puts a part in the place of the one that the extension had, or after the others.</summary>
    /// <param name="part">The part, whose content is copied.</param>
    /// <returns>The parts with the new one, or the same ones when the extension keeps this already.</returns>
    public ExtensionParts With(ExtensionPart part)
    {
        if (Find(part.Id) is { } old && old.Version == part.Version && old.Content.Span.SequenceEqual(part.Content.Span))
            return this;

        List<Entry> entries = [.. _entries];
        Entry added = CreateEntry(part);
        int place = entries.FindIndex(entry => IsOf(entry.Part, part.Id));

        if (place < 0)
            entries.Add(added);
        else
            entries[place] = added;

        // Another program can have written an id twice.
        entries.RemoveAll(entry => entry != added && IsOf(entry.Part, part.Id));

        return new(entries, _rest);
    }

    /// <summary>Takes away the part of an extension.</summary>
    /// <param name="id">The id of the extension. Case does not count.</param>
    /// <returns>The parts of the others, or the same ones when the extension keeps nothing.</returns>
    public ExtensionParts Without(string id)
        => Find(id) is null ? this : new([.. _entries.Where(entry => !IsOf(entry.Part, id))], _rest);

    /// <summary>Gets the bytes that these parts hold in memory beside those that other ones share with them.</summary>
    /// <param name="others">The parts that came of these by a change, or the other way round.</param>
    /// <returns>The number of bytes.</returns>
    public long GetSizeWithout(ExtensionParts others)
        => _entries.Except(others._entries).Sum(static entry => (long)entry.Bytes.Count);

    private static bool IsOf(ExtensionPart? part, string id)
        => string.Equals(part?.Id, id, StringComparison.OrdinalIgnoreCase);

    private static ExtensionParts Parse(byte[] section)
    {
        List<Entry> entries = [];
        var cursor = new Cursor(section, 0, section.Length);
        int start = 0;

        try
        {
            while (cursor.ReadBlock() is { Count: > 0 } id)
            {
                ArraySegment<byte> content = cursor.ReadBlock();

                entries.Add(new Entry(new ArraySegment<byte>(section, start, cursor.Position - start), id.AsSpan().SequenceEqual(s_partId) ? ReadPart(content) : null));
                start = cursor.Position;
            }
        }
        catch (Exception exception) when (exception is EndOfStreamException or InvalidDataException)
        {
            s_logger.Warn(exception, "The data of the extensions is damaged. What cannot be read is kept as it is.");
        }

        return new(entries, new ArraySegment<byte>(section, start, section.Length - start));
    }

    private static ExtensionPart? ReadPart(ArraySegment<byte> chunk)
    {
        var cursor = new Cursor(chunk.Array ?? [], chunk.Offset, chunk.Offset + chunk.Count);

        try
        {
            string id = Encoding.UTF8.GetString(cursor.ReadBlock());
            string name = Encoding.UTF8.GetString(cursor.ReadBlock());

            return new ExtensionPart(id, name, cursor.ReadNumber(), cursor.ReadBlock());
        }
        catch (Exception exception) when (exception is EndOfStreamException or InvalidDataException)
        {
            s_logger.Warn(exception, "The data of an extension is damaged. It is kept as it is.");
            return null;
        }
    }

    private static Entry CreateEntry(ExtensionPart part)
    {
        byte[] head = Build(writer =>
        {
            WriteBlock(writer, Encoding.UTF8.GetBytes(part.Id));
            WriteBlock(writer, Encoding.UTF8.GetBytes(part.Name));
            LEB128.Write(writer, part.Version);
            LEB128.Write(writer, part.Content.Length);
        });

        byte[] chunk =
        [
            .. Build(writer =>
            {
                WriteBlock(writer, s_partId);
                LEB128.Write(writer, (long)head.Length + part.Content.Length);
            }),
            .. head,
            .. part.Content.Span
        ];

        return new Entry(chunk, part with { Content = chunk.AsMemory(chunk.Length - part.Content.Length) });
    }

    private static byte[] Build(Action<BinaryWriterFast> write)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriterFast(stream);

        write(writer);
        writer.Flush();

        return stream.ToArray();
    }

    private static void WriteBlock(BinaryWriterFast writer, byte[] bytes)
    {
        LEB128.Write(writer, bytes.Length);
        writer.Write(bytes);
    }

    /// <summary>A chunk of the section as it is in the file, and the part that it holds, or <see langword="null"/> for one that cannot be read.</summary>
    private sealed class Entry(ArraySegment<byte> bytes, ExtensionPart? part)
    {
        public ArraySegment<byte> Bytes { get; } = bytes;

        public ExtensionPart? Part { get; } = part;
    }

    /// <summary>Reads numbers and blocks of bytes, which have their length before them, and never past the end.</summary>
    private sealed class Cursor(byte[] bytes, int start, int end)
    {
        private readonly BinaryReader _reader = new(new MemoryStream(bytes, 0, end) { Position = start });

        public int Position => (int)_reader.BaseStream.Position;

        public int ReadNumber()
            => LEB128.ReadInt(_reader);

        public ArraySegment<byte> ReadBlock()
        {
            long length = LEB128.ReadLong(_reader);

            if (length < 0 || length > end - Position)
                throw new InvalidDataException("A length is past the end of its chunk.");

            var block = new ArraySegment<byte>(bytes, Position, (int)length);

            _reader.BaseStream.Position += length;

            return block;
        }
    }
}
