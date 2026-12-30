using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// A copy of objects or sectors, as the clipboard of the editor has it. It can be kept in a file and placed again later (<see cref="AddPiece"/>), also in another level. <see cref="ILevelPieces"/> makes it.
/// </summary>
/// <remarks>
/// A piece has the full paths of the textures and models that it uses. A piece of objects also has the one of the level that it was copied from and, with a model, the one of the game folder. Whoever gets the file can read them.
/// </remarks>
public sealed class LevelPiece
{
    // Raise the version when the clipboard format of the editor changes, and keep reading the older ones.
    private const int Version = 1;

    private static ReadOnlySpan<byte> Mark => "TEpiece\0"u8;

    private LevelPiece(string engine, int width, int length, PieceNeeds needs, byte[] content, ReadOnlyMemory<byte> data)
        => (Engine, Width, Length, Needs, Content, Data) = (engine, width, length, needs, content, data);

    /// <summary>Gets the name of the engine of the level that the piece was copied from (<see cref="LevelContent.Engine"/>).</summary>
    public string Engine { get; }

    /// <summary>Gets the number of sectors along X, or 0 for a piece of objects.</summary>
    public int Width { get; }

    /// <summary>Gets the number of sectors along Z, or 0 for a piece of objects.</summary>
    public int Length { get; }

    /// <summary>Gets what a level needs to show the piece as it was.</summary>
    public PieceNeeds Needs { get; }

    /// <summary>Gets the whole piece as the bytes for a file (<see cref="Read"/>).</summary>
    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>Gets what the clipboard of the editor would hold.</summary>
    internal byte[] Content { get; }

    /// <summary>Gets whether the piece has sectors, and not objects.</summary>
    internal bool HasSectors => Width > 0;

    /// <summary>Reads a piece from the bytes of a file.</summary>
    /// <param name="data">The bytes (<see cref="Data"/>).</param>
    /// <returns>The piece.</returns>
    /// <exception cref="FormatException">The bytes are no piece, are damaged, or come from a later version of the editor.</exception>
    public static LevelPiece Read(ReadOnlyMemory<byte> data)
    {
        byte[] bytes = data.ToArray();

        if (!bytes.AsSpan().StartsWith(Mark))
            throw new FormatException("This is no piece of a level.");

        using var reader = new BinaryReader(new MemoryStream(bytes));

        try
        {
            reader.ReadBytes(Mark.Length);

            if (reader.ReadInt32() is var version && version is < 1 or > Version)
                throw new FormatException("The piece comes from a later version of the editor.");

            // Behind the checksum, everything is as it was written.
            if (!reader.ReadBytes(SHA256.HashSizeInBytes).AsSpan().SequenceEqual(SHA256.HashData(bytes.AsSpan((int)reader.BaseStream.Position))))
                throw new FormatException("The piece is damaged.");

            string engine = reader.ReadString();
            (int width, int length) = (reader.ReadInt32(), reader.ReadInt32());

            var needs = new PieceNeeds
            {
                Slots = ReadList(reader, static reader => new WadSlot((WadObjectKind)reader.ReadInt32(), reader.ReadUInt32())),
                Textures = ReadList(reader, static reader => reader.ReadString()),
                Models = ReadList(reader, static reader => reader.ReadString())
            };

            return new LevelPiece(engine, width, length, needs, reader.ReadBytes(reader.ReadInt32()), bytes);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException)
        {
            throw new FormatException("The piece is damaged.", exception);
        }
    }

    /// <summary>Makes a piece of what the clipboard would hold.</summary>
    /// <param name="engine">The engine of the level.</param>
    /// <param name="width">The number of sectors along X, or 0 for objects.</param>
    /// <param name="length">The number of sectors along Z, or 0 for objects.</param>
    /// <param name="needs">What the piece needs.</param>
    /// <param name="content">The bytes of the clipboard.</param>
    /// <returns>The piece.</returns>
    internal static LevelPiece Create(string engine, int width, int length, PieceNeeds needs, byte[] content)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        writer.Write(engine);
        writer.Write(width);
        writer.Write(length);
        WriteList(writer, needs.Slots, static (writer, slot) =>
        {
            writer.Write((int)slot.Kind);
            writer.Write(slot.Number);
        });
        WriteList(writer, needs.Textures, static (writer, file) => writer.Write(file));
        WriteList(writer, needs.Models, static (writer, file) => writer.Write(file));
        writer.Write(content.Length);
        writer.Write(content);
        writer.Flush();

        byte[] body = stream.ToArray();

        return new LevelPiece(engine, width, length, needs, content, (byte[])[.. Mark, .. BitConverter.GetBytes(Version), .. SHA256.HashData(body), .. body]);
    }

    private static IReadOnlyList<T> ReadList<T>(BinaryReader reader, Func<BinaryReader, T> read)
    {
        var items = new List<T>();

        for (int left = reader.ReadInt32(); left > 0; left--)
            items.Add(read(reader));

        return items;
    }

    private static void WriteList<T>(BinaryWriter writer, IReadOnlyList<T> items, Action<BinaryWriter, T> write)
    {
        writer.Write(items.Count);

        foreach (T item in items)
            write(writer, item);
    }
}

/// <summary>
/// What a piece of a level uses and does not bring along. The event sets of volumes come with it.
/// </summary>
public sealed record PieceNeeds
{
    /// <summary>Gets the slots of the wads. An object whose slot is missing is placed all the same, and the editor shows it as missing.</summary>
    public IReadOnlyList<WadSlot> Slots { get; init; } = [];

    /// <summary>Gets the full paths of the texture files. A face whose texture the level does not have keeps the one that it had before, so add the file first (<see cref="AddLevelFile"/>). An added face shows what the face of the sector shows then, also when the file is added later.</summary>
    public IReadOnlyList<string> Textures { get; init; } = [];

    /// <summary>Gets the full paths of the models. The piece adds a model to the level by itself, and only its file has to be there.</summary>
    public IReadOnlyList<string> Models { get; init; } = [];
}
