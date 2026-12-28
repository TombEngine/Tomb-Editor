#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TombLib.IO;

/// <summary>
/// What the extensions keep in a level file or a wad file: the section of the file with one part for each of them. A changed one takes its place, so it can be kept for an undo.
/// </summary>
/// <remarks>
/// <para>
/// The section is a list of chunks with an end mark, as everything in these files. A part is a chunk with the id and the name of the extension, the version, the bytes, and the numbers of the rooms and the objects that
/// the bytes name. What a later version adds comes after them.
/// </para>
/// <para>
/// Each part is written back with the very bytes that it was read with, but for the numbers of rooms and objects, which are the ones of the new file. So nothing is lost of an extension that is not there, of a chunk or a
/// value that a later version of the programs added, and of what is damaged: where the list cannot be read on, the rest of the section stays as it is behind the parts.
/// </para>
/// </remarks>
public sealed class ExtensionParts
{
    // The number of a room or an object that the level does not have any more.
    private const int Gone = -1;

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
    /// <param name="findRoom">Finds the room with a number of the file, or <see langword="null"/> for a wad.</param>
    /// <param name="findObject">Finds the object with a number of the file, or <see langword="null"/> for a wad.</param>
    /// <returns>The parts.</returns>
    public static ExtensionParts Read(ChunkReader chunkIO, long size, Func<long, object?>? findRoom = null, Func<long, object?>? findObject = null)
    {
        Stream stream = chunkIO.Raw.BaseStream;
        long left = stream.Length - stream.Position;

        // What comes before the section was read, and is not lost with a file that was cut off. At least the end mark of the file comes behind the section.
        if (size < 0 || size >= left)
        {
            chunkIO.EndEarly();
            size = left;
        }

        return Parse(chunkIO.ReadChunkArrayOfBytes(checked((int)size)), findRoom, findObject);
    }

    /// <summary>Writes the section, unless there is nothing in it.</summary>
    /// <param name="chunkIO">The writer, between two chunks of the file.</param>
    /// <param name="section">The chunk of the section, which each kind of file has its own one for.</param>
    /// <param name="findNumber">Finds the number that a room or an object has in the file, or <see langword="null"/> for one that is not in it. A wad has no finder: what was read stays as it is.</param>
    public void Write(ChunkWriter chunkIO, ChunkId section, Func<object, int?>? findNumber = null)
    {
        if (IsEmpty)
            return;

        List<ArraySegment<byte>> pieces = [.. _entries.SelectMany(entry => entry.GetBytes(findNumber)), _rest];

        section.ToStream(chunkIO.Raw);
        LEB128.Write(chunkIO.Raw, pieces.Sum(static bytes => (long)bytes.Count));

        foreach (ArraySegment<byte> bytes in pieces)
            chunkIO.Raw.Write(bytes.Array ?? [], bytes.Offset, bytes.Count);
    }

    /// <summary>Lets the references to a room or an object mean the one that takes its place in the level. When several take it, the pieces of a cut object, the references follow the first call only.</summary>
    /// <param name="old">The room or the object.</param>
    /// <param name="current">The other one.</param>
    /// <returns>The parts with these references, or the same ones when no reference to the old one is left.</returns>
    public ExtensionParts Follow(object old, object current)
    {
        return Parts.Any(part => part.Rooms.Concat(part.Objects).Any(reference => reference.EndsWith(old)))
            ? new([.. _entries.Select(FollowIn)], _rest)
            : this;

        Entry FollowIn(Entry entry)
            => entry.Part is { } part ? entry with { Part = part with { Rooms = FollowAll(part.Rooms), Objects = FollowAll(part.Objects) } } : entry;

        IReadOnlyList<ExtensionReference> FollowAll(IReadOnlyList<ExtensionReference> references)
            => [.. references.Select(reference => reference.Follow(old, current))];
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
        if (Find(part.Id) is { } old && old.Version == part.Version && old.Content.Span.SequenceEqual(part.Content.Span)
            && old.Rooms.SequenceEqual(part.Rooms) && old.Objects.SequenceEqual(part.Objects))
            return this;

        List<Entry> entries = [.. _entries];
        Entry added = CreateEntry(part);
        int place = entries.FindIndex(entry => IsOf(entry.Part, part.Id));

        if (place < 0)
            entries.Add(added);
        else
            entries[place] = added;

        // Another program can have written an id twice.
        entries.RemoveAll(entry => !ReferenceEquals(entry, added) && IsOf(entry.Part, part.Id));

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
        => _entries.Except(others._entries).Sum(static entry => (long)Math.Max(entry.Chunk.Count, entry.Head.Count));

    private static bool IsOf(ExtensionPart? part, string id)
        => string.Equals(part?.Id, id, StringComparison.OrdinalIgnoreCase);

    private static ExtensionParts Parse(byte[] section, Func<long, object?>? findRoom, Func<long, object?>? findObject)
    {
        List<Entry> entries = [];
        var cursor = new Cursor(section, 0, section.Length);
        int start = 0;

        try
        {
            while (cursor.ReadBlock() is { Count: > 0 } id)
            {
                ArraySegment<byte> payload = cursor.ReadBlock();
                var chunk = new ArraySegment<byte>(section, start, cursor.Position - start);

                entries.Add(id.AsSpan().SequenceEqual(s_partId) && ReadPart(section, payload, findRoom, findObject) is { } entry ? entry with { Chunk = chunk } : new Entry { Chunk = chunk });
                start = cursor.Position;
            }
        }
        catch (Exception exception) when (exception is EndOfStreamException or InvalidDataException)
        {
            s_logger.Warn(exception, "The data of the extensions is damaged. What cannot be read is kept as it is.");
        }

        return new(entries, new ArraySegment<byte>(section, start, section.Length - start));
    }

    private static Entry? ReadPart(byte[] section, ArraySegment<byte> payload, Func<long, object?>? findRoom, Func<long, object?>? findObject)
    {
        int end = payload.Offset + payload.Count;
        var cursor = new Cursor(section, payload.Offset, end);

        try
        {
            var part = new ExtensionPart(Encoding.UTF8.GetString(cursor.ReadBlock()), Encoding.UTF8.GetString(cursor.ReadBlock()), cursor.ReadNumber(), cursor.ReadBlock());
            var head = new ArraySegment<byte>(section, payload.Offset, cursor.Position - payload.Offset);

            part = part with { Rooms = ReadReferences(cursor, findRoom), Objects = ReadReferences(cursor, findObject) };

            return new Entry { Part = part, Head = head, Tail = new ArraySegment<byte>(section, cursor.Position, end - cursor.Position) };
        }
        catch (Exception exception) when (exception is EndOfStreamException or InvalidDataException)
        {
            s_logger.Warn(exception, "The data of an extension is damaged. It is kept as it is.");
            return null;
        }
    }

    private static List<ExtensionReference> ReadReferences(Cursor cursor, Func<long, object?>? find)
    {
        List<ExtensionReference> references = [];
        int count = cursor.ReadNumber();

        if (count < 0)
            throw new InvalidDataException("A list is shorter than nothing.");

        for (int i = 0; i < count; i++)
        {
            int number = cursor.ReadNumber();

            references.Add(new ExtensionReference(find?.Invoke(number)));
        }

        return references;
    }

    private static Entry CreateEntry(ExtensionPart part)
    {
        byte[] start = Build(writer =>
        {
            WriteBlock(writer, Encoding.UTF8.GetBytes(part.Id));
            WriteBlock(writer, Encoding.UTF8.GetBytes(part.Name));
            LEB128.Write(writer, part.Version);
            LEB128.Write(writer, part.Content.Length);
        });

        byte[] head = [.. start, .. part.Content.Span];

        return new Entry { Part = part with { Content = head.AsMemory(start.Length) }, Head = head };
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

    /// <summary>A chunk of the section.</summary>
    private sealed record Entry
    {
        /// <summary>Gets the chunk as it was read, or nothing for a part that was made since.</summary>
        public ArraySegment<byte> Chunk { get; init; } = ArraySegment<byte>.Empty;

        /// <summary>Gets the part, or <see langword="null"/> when the chunk is another one or damaged.</summary>
        public ExtensionPart? Part { get; init; }

        /// <summary>Gets what is before the numbers of the rooms in the part.</summary>
        public ArraySegment<byte> Head { get; init; } = ArraySegment<byte>.Empty;

        /// <summary>Gets what is behind the numbers of the objects in the part.</summary>
        public ArraySegment<byte> Tail { get; init; } = ArraySegment<byte>.Empty;

        public IReadOnlyList<ArraySegment<byte>> GetBytes(Func<object, int?>? findNumber)
        {
            // Without a finder, as in a wad, the numbers of a part that was read stay as they are.
            if (Part is null || (Chunk.Count > 0 && (findNumber is null || (Part.Rooms.Count == 0 && Part.Objects.Count == 0))))
                return [Chunk];

            byte[] numbers = Build(writer =>
            {
                foreach (IReadOnlyList<ExtensionReference> references in new[] { Part.Rooms, Part.Objects })
                {
                    LEB128.Write(writer, references.Count);

                    foreach (ExtensionReference reference in references)
                        LEB128.Write(writer, FindNumber(reference));
                }
            });

            byte[] start = Build(writer =>
            {
                WriteBlock(writer, s_partId);
                LEB128.Write(writer, (long)Head.Count + numbers.Length + Tail.Count);
            });

            return [start, Head, numbers, Tail];

            int FindNumber(ExtensionReference reference)
                => reference.Find<object>(instance => findNumber?.Invoke(instance) is not null) is { } instance ? findNumber?.Invoke(instance) ?? Gone : Gone;
        }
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
