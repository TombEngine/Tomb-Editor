using System.IO;
using System.Text;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.Infrastructure;

/// <summary>
/// Cuts a level file of the original games, of TRNG or of TRX into its parts, so a test that compares the bytes of a file can say which part of it changed. The parts are in the order of the file;
/// packed parts are unpacked. Every byte of the file is in a part, but for the sizes of the packed parts.
/// </summary>
internal static class ClassicLevelFile
{
    private const int PageSize = 256 * 256;

    /// <summary>Gets the parts of a level file by their names. Each room is a part.</summary>
    /// <param name="version">The engine that the file is for.</param>
    /// <param name="file">The bytes of the file.</param>
    /// <param name="roomNames">The names of the rooms, in the order of the file.</param>
    /// <exception cref="InvalidDataException">The file does not have the shape that the engine reads.</exception>
    public static IReadOnlyList<(string Name, byte[] Bytes)> PartsOf(TRVersion.Game version, byte[] file, IReadOnlyList<string> roomNames)
    {
        var parts = new List<(string Name, byte[] Bytes)>();
        var level = new Reader(file, parts);

        level.Take("version", sizeof(uint));

        if (version.Native() >= TRVersion.Game.TR4)
            ReadPackedFile(level, version, parts, roomNames);
        else
            ReadPlainFile(level, version, roomNames);

        // The compiler writes this only when the level has something for it.
        if (version.IsTRX() && level.HasMore)
            ReadBesideTheLevel(level, parts);

        if (version.IsNG())
            ReadTrngHeader(level);

        level.End();
        return parts;
    }

    // TR1 to TR3: the textures, the geometry and the sounds follow each other as they are.
    private static void ReadPlainFile(Reader level, TRVersion.Game version, IReadOnlyList<string> roomNames)
    {
        TRVersion.Game native = version.Native();

        if (native != TRVersion.Game.TR1)
        {
            level.Take("palette", 256 * 3);
            level.Take("16-bit palette", 256 * 4);
        }

        int pages = level.Count("number of texture pages");
        level.Take("8-bit textures", pages * PageSize);

        if (native != TRVersion.Game.TR1)
            level.Take("16-bit textures", pages * PageSize * 2);

        ReadGeometry(level, version, roomNames);

        if (native == TRVersion.Game.TR1)
        {
            level.Table("samples", 1);
            level.Table("sample places", sizeof(uint));
        }
    }

    // TR4, TRNG and TR5: the textures are packed, and so is the geometry but for TR5. The sounds follow the geometry.
    private static void ReadPackedFile(Reader level, TRVersion.Game version, List<(string Name, byte[] Bytes)> parts, IReadOnlyList<string> roomNames)
    {
        level.Take("numbers of texture pages", 3 * sizeof(ushort));
        level.TakePacked("32-bit textures");
        level.TakePacked("16-bit textures");
        level.TakePacked("font and sky textures");

        byte[] geometry;

        if (version == TRVersion.Game.TR5)
        {
            level.Take("Lara and weather", 2 * sizeof(ushort) + 28);

            int size = level.Skip();
            level.Skip();
            geometry = level.Bytes(size);
        }
        else
        {
            geometry = level.Unpacked();
        }

        var inner = new Reader(geometry, parts);
        ReadGeometry(inner, version, roomNames);
        inner.Take("end of the geometry", 3 * sizeof(ushort));
        inner.End();

        int samples = level.Count("number of samples");

        for (int i = 0; i < samples; i++)
            level.TakeSample("sample " + i);
    }

    private static void ReadGeometry(Reader level, TRVersion.Game version, IReadOnlyList<string> roomNames)
    {
        TRVersion.Game native = version.Native();
        bool hasPackedTextures = native >= TRVersion.Game.TR4;

        level.Take("filler", sizeof(uint));

        int rooms = native == TRVersion.Game.TR5 ? level.Count("number of rooms") : level.ShortCount("number of rooms");

        if (rooms != roomNames.Count)
            throw new InvalidDataException($"The file has {rooms} rooms and not {roomNames.Count}.");

        for (int i = 0; i < rooms; i++)
            level.TakeRoom($"room {i} ({roomNames[i]})", native);

        level.Table("floor data", sizeof(ushort));
        level.Table("meshes", sizeof(ushort));
        level.Table("mesh pointers", sizeof(uint));
        level.Table("animations", hasPackedTextures ? 40 : 32);
        level.Table("state changes", 6);
        level.Table("animation dispatches", 8);
        level.Table("animation commands", sizeof(ushort));
        level.Table("mesh trees", sizeof(int));
        level.Table("frames", sizeof(ushort));
        level.Table("moveables", native == TRVersion.Game.TR5 ? 20 : 18);
        level.Table("static meshes", 32);

        if (native < TRVersion.Game.TR3)
            level.Table("texture infos", 20);

        if (hasPackedTextures)
            level.Take("mark of the sprites", native == TRVersion.Game.TR5 ? 4 : 3);

        level.Table("sprite textures", 16);
        level.Table("sprite sequences", 8);
        level.Table("cameras and sinks", 16);

        if (hasPackedTextures)
            level.Table("flyby cameras", 40);

        level.Table("sound sources", 16);

        int boxes = level.Table("boxes", native == TRVersion.Game.TR1 ? 20 : 8);
        level.Table("overlaps", sizeof(ushort));
        level.Take("zones", boxes * (native == TRVersion.Game.TR1 ? 6 : 10) * sizeof(ushort));
        level.Table("animated textures", sizeof(ushort));

        if (hasPackedTextures)
            level.Take("number of scrolling textures and mark of the texture infos", native == TRVersion.Game.TR5 ? 5 : 4);

        if (native >= TRVersion.Game.TR3)
            level.Table("texture infos", native switch { TRVersion.Game.TR3 => 20, TRVersion.Game.TR4 => 38, _ => 40 });

        level.Table("items", native == TRVersion.Game.TR1 ? 22 : 24);

        if (hasPackedTextures)
        {
            level.Table("AI objects", 24);
        }
        else
        {
            level.Take("light map", 32 * 256);

            if (native == TRVersion.Game.TR1)
                level.Take("palette", 256 * 3);

            level.ShortTable("cinematic frames", 16);
        }

        int soundMapSize = level.ShortCount("size of the demo data (with TRNG of the sound map)");

        level.Take("sound map", (version.IsNG() ? soundMapSize : TrCatalog.GetLimit(version, Limit.SoundMapSize)) * sizeof(short));
        level.Table("sound details", 8);

        if (native != TRVersion.Game.TR1)
            level.Table("sample indices", sizeof(uint));
    }

    // What TRX reads behind the level of the original game: blocks of a type each, in chunks.
    private static void ReadBesideTheLevel(Reader level, List<(string Name, byte[] Bytes)> parts)
    {
        level.Take("header of the TRX data", 3 * sizeof(uint));

        var data = new Reader(level.Unpacked(), parts);
        data.Take("tests of the TRX data", 2 * sizeof(uint));

        int chunks = data.Count("number of TRX chunks");

        for (int i = 0; i < chunks; i++)
        {
            int type = data.Skip();
            int blocks = data.Skip();
            data.Skip();

            for (int j = 0; j < blocks; j++)
            {
                int blockType = data.Skip();
                int elements = data.Skip();
                data.Take($"TRX chunk {type}, block {blockType}, {elements} entries", data.Skip());
            }
        }

        data.End();
    }

    // What TRNG reads behind the level: chunks that each begin with their size in words and their number, and an empty one at the end.
    private static void ReadTrngHeader(Reader level)
    {
        level.Take("mark of the TRNG header", 2);

        while (level.NextShort() != 0)
            level.Take($"TRNG chunk {level.NextShort(1):X4}", level.NextShort() * sizeof(ushort));

        level.Take("end of the TRNG header", 3 * sizeof(uint));
    }

    private sealed class Reader(byte[] bytes, List<(string Name, byte[] Bytes)> parts)
    {
        private int _position;

        /// <summary>Gets whether bytes are left behind the last part.</summary>
        public bool HasMore
            => Left > 0;

        private int Left
            => bytes.Length - _position;

        /// <summary>Gets one of the next words without reading it.</summary>
        public ushort NextShort(int word = 0)
            => BitConverter.ToUInt16(bytes, _position + word * sizeof(ushort));

        public void End()
        {
            if (Left != 0)
                throw new InvalidDataException($"{Left} bytes are left behind the last part, {parts[^1].Name}.");
        }

        public byte[] Bytes(int size)
        {
            if (size < 0 || size > Left)
                throw new InvalidDataException($"{size} bytes are asked for behind the part {(parts.Count > 0 ? parts[^1].Name : "none")}, and {Left} are left.");

            _position += size;
            return bytes[(_position - size).._position];
        }

        public void Take(string name, int size)
            => parts.Add((name, Bytes(size)));

        /// <summary>Reads a number that is no part.</summary>
        public int Skip()
            => BitConverter.ToInt32(Bytes(sizeof(int)));

        public int Count(string name)
        {
            Take(name, sizeof(int));
            return BitConverter.ToInt32(parts[^1].Bytes);
        }

        public int ShortCount(string name)
        {
            Take(name, sizeof(ushort));
            return BitConverter.ToUInt16(parts[^1].Bytes);
        }

        /// <summary>Takes a number of entries and the entries as one part, and gives the number.</summary>
        public int Table(string name, int entrySize)
        {
            int count = BitConverter.ToInt32(bytes, _position);
            Take(name, sizeof(int) + count * entrySize);
            return count;
        }

        public void ShortTable(string name, int entrySize)
            => Take(name, sizeof(ushort) + BitConverter.ToUInt16(bytes, _position) * entrySize);

        public byte[] Unpacked()
        {
            int size = Skip();
            byte[] unpacked = ZLib.DecompressData(Bytes(Skip()));

            return unpacked.Length == size ? unpacked : throw new InvalidDataException($"A packed part has {unpacked.Length} bytes and not {size}.");
        }

        public void TakePacked(string name)
            => parts.Add((name, Unpacked()));

        public void TakeSample(string name)
            => Take(name, 2 * sizeof(uint) + BitConverter.ToInt32(bytes, _position + sizeof(uint)));

        public void TakeRoom(string name, TRVersion.Game native)
        {
            int start = _position;

            if (native == TRVersion.Game.TR5)
            {
                if (Encoding.ASCII.GetString(Bytes(4)) != "XELA")
                    throw new InvalidDataException($"The part {name} does not begin as a room of TR5.");

                Bytes(Skip());
            }
            else
            {
                Bytes(16);
                Bytes(Skip() * sizeof(ushort));
                Entries(32);

                int width = BitConverter.ToUInt16(Bytes(sizeof(ushort)));
                int depth = BitConverter.ToUInt16(Bytes(sizeof(ushort)));
                Bytes(width * depth * 8);

                Bytes(native switch { TRVersion.Game.TR1 => 2, TRVersion.Game.TR2 => 6, _ => 4 });
                Entries(native switch { TRVersion.Game.TR1 => 18, TRVersion.Game.TR4 => 46, _ => 24 });
                Entries(native == TRVersion.Game.TR1 ? 18 : 20);
                Bytes(native < TRVersion.Game.TR3 ? 4 : 7);
            }

            int size = _position - start;
            _position = start;
            Take(name, size);
        }

        private void Entries(int entrySize)
            => Bytes(BitConverter.ToUInt16(Bytes(sizeof(ushort))) * entrySize);
    }
}
