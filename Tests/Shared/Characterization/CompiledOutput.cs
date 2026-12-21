using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using K4os.Compression.LZ4;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Utils;
using TombLib.Wad;

namespace TestSupport;

/// <summary>
/// The compiled output of a level as text for goldens, in two parts. <see cref="Portable"/> holds what every platform computes alike: the warnings and
/// the sections of the compiler's intermediate lists (rooms, floor data, object textures, meshes, animations, pathfinding, items, sound map) and, for
/// TombEngine, the pixels of the texture atlases decoded from the file. <see cref="WindowsOnly"/> holds what goes through GDI+ (the font, sky and TR5
/// extra pages, the 8-bit palettes of TR1 to TR3) or carries exact float bits: the checksum of the whole file and of its blocks. Windows is authoritative
/// for both; the first part is compared on Linux too.
/// </summary>
public sealed class CompiledOutput
{
    // Fields of a compiled room that the compilers use while they build the level and do not write.
    private static readonly string[] s_roomHelperFields =
        ["AlternateKind", "Visited", "Flipped", "FlippedRoom", "BaseRoom", "OriginalRoom", "Polygons"];

    // The lists of the classic compiler, in the order the level file stores them, by the title in the golden.
    private static readonly (string Title, string Field)[] s_classicLists =
    [
        ("meshes", "_meshes"), ("mesh pointers", "_meshPointers"), ("animations", "_animations"), ("state changes", "_stateChanges"),
        ("anim dispatches", "_animDispatches"), ("anim commands", "_animCommands"), ("mesh trees", "_meshTrees"), ("frames", "_frames"),
        ("moveables", "_moveables"), ("static meshes", "_staticMeshes"), ("sprite textures", "_spriteTextures"), ("sprite sequences", "_spriteSequences"),
        ("cameras", "_cameras"), ("flyby cameras", "_flyByCameras"), ("sound sources", "_soundSources"), ("boxes", "_boxes"), ("overlaps", "_overlaps"),
        ("zones", "_zones"), ("items", "_items"), ("ai items", "_aiItems")
    ];

    // The extra data that the TRX engines read from the end of the level file. The texture pages stay empty because the levels keep the default
    // TrxTextureBitDepth; an 8-bit depth would pack the pages through GDI+ (PackTextureMap32To8Bit) and belong in the Windows part.
    private static readonly (string Title, string Method)[] s_trxData =
    [
        ("trx flyby cameras", "GenerateFlybyCameras"), ("trx sector edits", "GenerateTrxSectorEdits"), ("trx texture pages", "GenerateTrxTexPages"),
        ("trx sound effects", "GenerateTrxSFXData"), ("trx item names", "GenerateTrxItemNameEdits"),
        ("trx moveable properties", "GenerateTrxGlobalMoveableProperties"), ("trx instance properties", "GenerateTrxInstanceMoveableProperties"),
        ("trx overlap indices", "GenerateTrxOverlapIndices")
    ];

    // The lists of the TombEngine compiler, in the order the level file stores them.
    private static readonly (string Title, string Field)[] s_tombEngineLists =
    [
        ("meshes", "_meshes"), ("mesh trees", "_meshTrees"), ("moveables", "_moveables"), ("static meshes", "_staticMeshes"),
        ("sprite textures", "_spriteTextures"), ("sprite sequences", "_spriteSequences"), ("boxes", "_boxes"), ("overlaps", "_overlaps"),
        ("zones", "_zones"), ("mirrors", "_mirrors"), ("items", "_items"), ("ai items", "_aiItems"), ("cameras", "_cameras"),
        ("flyby cameras", "_flyByCameras"), ("sinks", "_sinks"), ("sound sources", "_soundSources")
    ];

    private CompiledOutput(string portable, string windowsOnly)
    {
        Portable = portable;
        WindowsOnly = windowsOnly;
    }

    /// <summary>Gets the part of the output that is the same on every platform.</summary>
    public string Portable { get; }

    /// <summary>Gets the part of the output that only Windows computes as the editor ships it (GDI+, exact float bits).</summary>
    public string WindowsOnly { get; }

    /// <summary>Compiles a level with the compiler of its game version and describes the output.</summary>
    /// <param name="level">The level, with its wads and textures in memory.</param>
    /// <param name="fillGameFolder">Puts files into the game folder (its path is the argument) before the compile, or <see langword="null"/>.</param>
    public static CompiledOutput Of(Level level, Action<string>? fillGameFolder = null)
    {
        bool tombEngine = level.IsTombEngine;
        CompiledLevel compiled = CompiledLevel.Compile(level, compiler => tombEngine
            ? DescribeTombEngine(level, compiler)
            : DescribeClassic(level, compiler), fillGameFolder);

        var portable = new StringBuilder();
        var windowsOnly = new StringBuilder();

        portable.AppendLine("warnings: " + Invariant.I(compiled.Warnings.Count));

        foreach (string warning in compiled.Warnings)
            portable.AppendLine("  " + warning);

        portable.Append(compiled.State);

        if (tombEngine)
            DescribeTombEngineFile(compiled.File, level.Settings.CompressTextures, portable, windowsOnly);
        else
            DescribeClassicFile(level.Settings.GameVersion, compiled.File, windowsOnly);

        return new CompiledOutput(portable.ToString(), windowsOnly.ToString());
    }

    private static string DescribeClassic(Level level, LevelCompiler compiler)
    {
        var text = new StringBuilder();
        var rooms = (Room?[])CompilerStateText.RequiredField(compiler, "_sortedRooms");
        var tempRooms = (IDictionary)CompilerStateText.RequiredField(compiler, "_tempRooms");
        object textures = CompilerStateText.RequiredField(compiler, "_textureInfoManager");
        var texturePages = (byte[])CompilerStateText.RequiredField(compiler, "_texture32Data");

        WriteRooms(text, rooms.OfType<Room>(), tempRooms);
        WriteFloorData(text, (IList)CompilerStateText.RequiredField(compiler, "_floorData"));
        byte[] pluginFloorData = CompilerStateText.Entries(CompilerStateText.RequiredField(compiler, "_pluginFloorData")).Cast<byte>().ToArray();
        text.AppendLine("plugin floor data: " + CompilerStateText.Summary(pluginFloorData));
        text.AppendLine("object textures: " + CompilerStateText.Summary(CompilerStateText.Written(writer => CompilerStateText.Call(textures, "WriteTextureInfos", writer, level))));
        text.AppendLine("animated textures: " + CompilerStateText.Summary(CompilerStateText.Written(writer => CompilerStateText.Call(textures, "WriteAnimatedTextures", writer))));
        text.AppendLine("uv rotate sets: " + Invariant.I((int)(CompilerStateText.Property(textures, "UvRotateCount") ?? 0)));

        foreach ((string title, string field) in s_classicLists)
            WriteList(text, title, CompilerStateText.Field(compiler, field));

        WriteSoundMap(text, compiler);
        text.AppendLine("texture pages: " + Invariant.I(texturePages.Length / (256 * 256 * 4)) + " " + CompilerStateText.Summary(texturePages));

        if (level.IsTRX)
        {
            foreach ((string title, string method) in s_trxData)
                WriteList(text, title, CompilerStateText.Call(compiler, method));
        }

        return text.ToString();
    }

    private static string DescribeTombEngine(Level level, LevelCompiler compiler)
    {
        var text = new StringBuilder();
        var tempRooms = (IDictionary)CompilerStateText.RequiredField(compiler, "_tempRooms");
        object textures = CompilerStateText.RequiredField(compiler, "_textureInfoManager");
        var materials = (IDictionary)CompilerStateText.RequiredField(compiler, "_materialDictionary");
        var script = (KeyValuePair<int, string>)CompilerStateText.RequiredField(compiler, "_luaPropertyScriptBlob");

        WriteRooms(text, level.ExistingRooms, tempRooms);
        WriteFloorData(text, (IList)CompilerStateText.RequiredField(compiler, "_floorData"));
        text.AppendLine("animated textures: " + CompilerStateText.Summary(CompilerStateText.Written(writer => CompilerStateText.Call(textures, "WriteAnimatedTextures", writer))));

        foreach ((string title, string field) in s_tombEngineLists)
        {
            object? list = CompilerStateText.Field(compiler, field);
            WriteList(text, title, list);

            // A mirror is a plane and the room it reflects in; written in full, so a change shows which plane moved.
            if (field == "_mirrors")
            {
                foreach (object? mirror in CompilerStateText.Entries(list))
                    text.AppendLine("  " + CompilerStateText.Line(mirror));
            }
        }

        // The compiler writes the name, the type and the found maps of a material; its paths are those of the machine.
        text.AppendLine("materials: " + Invariant.I(materials.Count));

        foreach (MaterialData material in materials.Values)
        {
            text.AppendLine("  " + material.Name + " type=" + Invariant.I(material.Type) + " maps=" + Flag(material.IsNormalMapFound) + Flag(material.IsHeightMapFound)
                + Flag(material.IsAmbientOcclusionMapFound) + Flag(material.IsRoughnessMapFound) + Flag(material.IsSpecularMapFound) + Flag(material.IsEmissiveMapFound));
        }

        text.AppendLine("lua property script: " + Invariant.I(script.Key) + " " + LuaScriptSummary(script.Value));
        WriteSoundMap(text, compiler);

        return text.ToString();
    }

    private static string Flag(bool value)
        => value ? "1" : "0";

    // The checksum covers the text of the lines, so it is the same whichever line ending the script has; a script whose lines end with CR LF says so apart, so a
    // change of the line ending shows as that and not as a change of the text.
    private static string LuaScriptSummary(string script)
    {
        string checksum = TextChecksum.OfLines(script.Split('\n').Select(static line => line.TrimEnd('\r')));

        return script.Contains('\r') ? checksum + " ends=CRLF" : checksum;
    }

    // Every compiled room in the order of the file: its fields, a list as a count and a checksum, and its portals in full.
    private static void WriteRooms(StringBuilder text, IEnumerable<Room> rooms, IDictionary tempRooms)
    {
        var ordered = rooms.ToList();
        text.AppendLine("rooms: " + Invariant.I(ordered.Count));

        for (int i = 0; i < ordered.Count; i++)
        {
            object compiled = tempRooms[ordered[i]] ?? throw new InvalidOperationException("The compiler has no data of the room " + ordered[i].Name + ".");
            text.AppendLine("  " + Invariant.I(i) + " " + ordered[i].Name + ":");

            foreach ((string name, object? value) in CompilerStateText.Members(compiled, s_roomHelperFields))
            {
                if (value is IEnumerable and not string)
                    text.AppendLine("    " + name + ": " + CompilerStateText.Summary(value));
                else
                    text.AppendLine("    " + name + ": " + CompilerStateText.Line(value));

                if (name == "Portals")
                {
                    foreach (object? portal in CompilerStateText.Entries(value))
                        text.AppendLine("      " + CompilerStateText.Line(portal));
                }
            }
        }
    }

    // The floor data words in full, sixteen to a line, so a change shows where it is.
    private static void WriteFloorData(StringBuilder text, IList words)
    {
        text.AppendLine("floor data: " + Invariant.I(words.Count) + " words");

        for (int start = 0; start < words.Count; start += 16)
        {
            var line = Enumerable.Range(start, Math.Min(16, words.Count - start)).Select(index => ((ushort)(words[index] ?? 0)).ToString("x4"));
            text.AppendLine("  " + start.ToString("x4") + ": " + string.Join(" ", line));
        }
    }

    private static void WriteList(StringBuilder text, string title, object? list)
        => text.AppendLine(title + ": " + CompilerStateText.Summary(list));

    // The sound map (which sound id plays which sound info) as its used entries, and the ids of the sound infos.
    private static void WriteSoundMap(StringBuilder text, LevelCompiler compiler)
    {
        var map = (short[])CompilerStateText.RequiredField(compiler, "_finalSoundMap");
        var infos = CompilerStateText.Entries(CompilerStateText.Field(compiler, "_finalSoundInfosList")).Cast<WadSoundInfo>();
        var used = Enumerable.Range(0, map.Length).Where(id => map[id] >= 0).Select(id => Invariant.I(id) + "=" + Invariant.I(map[id]));

        text.AppendLine("sound map: " + Invariant.I(map.Length) + " entries, used: " + string.Join(" ", used));
        text.AppendLine("sound infos: " + string.Join(" ", infos.Select(info => Invariant.I(info.Id))));

        // TR2 and TR3 keep their samples in MAIN.SFX, so their compiler loads none.
        if (CompilerStateText.Field(compiler, "_finalSamplesList") is IList samples)
            text.AppendLine("samples: " + string.Join(" ", samples.Cast<WadSample>().Select(sample => CompilerStateText.Summary(sample.Data))));
    }

    // TR4, TRNG and TR5 keep their textures and (but for TR5) their geometry in zlib blocks; the blocks are shown inflated, so a difference says where
    // it is. TR1 to TR3 and TRX store everything as it is.
    private static void DescribeClassicFile(TRVersion.Game version, byte[] file, StringBuilder windowsOnly)
    {
        windowsOnly.AppendLine("file: " + CompilerStateText.Summary(file));

        if (version is not (TRVersion.Game.TR4 or TRVersion.Game.TRNG or TRVersion.Game.TR5))
            return;

        using var reader = new BinaryReader(new MemoryStream(file));
        reader.ReadBytes(4 + 3 * 2);

        foreach (string block in new[] { "32-bit textures", "16-bit textures", "font and sky textures" })
            windowsOnly.AppendLine(block + ": " + CompilerStateText.Summary(Inflate(reader)));

        if (version == TRVersion.Game.TR5)
        {
            reader.ReadBytes(2 + 2 + 28);
            int size = reader.ReadInt32();
            reader.ReadInt32();
            windowsOnly.AppendLine("geometry: " + CompilerStateText.Summary(reader.ReadBytes(size)));
        }
        else
        {
            windowsOnly.AppendLine("geometry: " + CompilerStateText.Summary(Inflate(reader)));
        }

        windowsOnly.AppendLine("sounds and trailer: " + CompilerStateText.Summary(reader.ReadBytes(file.Length - (int)reader.BaseStream.Position)));
    }

    private static byte[] Inflate(BinaryReader reader)
    {
        int size = reader.ReadInt32();
        int compressedSize = reader.ReadInt32();
        byte[] data = ZLib.DecompressData(reader.ReadBytes(compressedSize));

        if (data.Length != size)
            throw new InvalidDataException("A zlib block of the level file does not have the size its header gives.");

        return data;
    }

    // A TombEngine file: a header, then the media, the geometry and the dynamic data, each in LZ4 chunks. The header holds the version of the compiler
    // and a hash of the machine name (randomized per process), so the whole-file checksum leaves those eight bytes out. The atlases in the media are PNG
    // files; they are compared as decoded pixels, because another PNG encoder could write the same pixels in other bytes. The sky page comes from GDI+.
    // With compressed textures the pictures are DDS files that DirectXTex wrote, and only the bytes of the media block are shown.
    private static void DescribeTombEngineFile(byte[] file, bool compressedTextures, StringBuilder portable, StringBuilder windowsOnly)
    {
        byte[] stable = [.. file.AsSpan(0, 4), .. file.AsSpan(12)];
        windowsOnly.AppendLine("file without version and machine: " + CompilerStateText.Summary(stable));

        using var reader = new BinaryReader(new MemoryStream(file));
        reader.ReadBytes(16);

        byte[] media = Unpack(reader);
        byte[] geometry = Unpack(reader);
        byte[] dynamic = Unpack(reader);

        windowsOnly.AppendLine("media: " + CompilerStateText.Summary(media));
        windowsOnly.AppendLine("geometry: " + CompilerStateText.Summary(geometry));
        windowsOnly.AppendLine("dynamic data: " + CompilerStateText.Summary(dynamic));

        if (compressedTextures)
            return;

        using var mediaReader = new BinaryReader(new MemoryStream(media));

        foreach (string atlas in new[] { "rooms", "moveables", "statics", "animated" })
        {
            int count = mediaReader.ReadInt32();
            portable.AppendLine(atlas + " atlases: " + Invariant.I(count));

            for (int i = 0; i < count; i++)
            {
                portable.AppendLine("  color: " + Picture(mediaReader));

                foreach (string map in new[] { "normal", "roughness, specular and height", "emissive" })
                {
                    if (mediaReader.ReadBoolean())
                        portable.AppendLine("  " + map + ": " + Map(mediaReader));
                }
            }
        }

        int sprites = mediaReader.ReadInt32();
        portable.AppendLine("sprite atlases: " + Invariant.I(sprites));

        for (int i = 0; i < sprites; i++)
            portable.AppendLine("  " + Picture(mediaReader));

        windowsOnly.AppendLine("sky: " + Picture(mediaReader));
        portable.AppendLine("sounds: " + CompilerStateText.Summary(mediaReader.ReadBytes(media.Length - (int)mediaReader.BaseStream.Position)));
    }

    // A picture of the media block: its size, then the length of the PNG file and the file; written as its size and a checksum of its decoded pixels.
    private static string Picture(BinaryReader reader)
    {
        int width = reader.ReadInt32();
        int height = reader.ReadInt32();
        ImageC image = Decode(reader);

        if (image.Width != width || image.Height != height)
            throw new InvalidDataException("A picture of the level file does not have the size its header gives.");

        return Pixels(image);
    }

    // A map of an atlas (normal, roughness and emissive maps) has the size of its color map and is stored without it.
    private static string Map(BinaryReader reader)
        => Pixels(Decode(reader));

    private static ImageC Decode(BinaryReader reader)
    {
        int length = reader.ReadInt32();
        return ImageC.DecodeTexture(new MemoryStream(reader.ReadBytes(length)));
    }

    private static string Pixels(ImageC image)
        => Invariant.I(image.Width) + "x" + Invariant.I(image.Height) + " pixels fnv=" + TextChecksum.Of(image.ToByteArray());

    private static byte[] Unpack(BinaryReader reader)
    {
        long size = reader.ReadInt64();
        reader.ReadInt64();

        uint chunks = reader.ReadUInt32();
        var result = new MemoryStream();

        for (uint i = 0; i < chunks; i++)
        {
            int chunkSize = (int)reader.ReadUInt32();
            int compressedSize = (int)reader.ReadUInt32();
            byte[] compressed = reader.ReadBytes(compressedSize);
            byte[] chunk = new byte[chunkSize];

            if (LZ4Codec.Decode(compressed, 0, compressedSize, chunk, 0, chunkSize) != chunkSize)
                throw new InvalidDataException("An LZ4 chunk of the level file does not have the size its header gives.");

            result.Write(chunk);
        }

        if (result.Length != size)
            throw new InvalidDataException("An LZ4 block of the level file does not have the size its header gives.");

        return result.ToArray();
    }
}
