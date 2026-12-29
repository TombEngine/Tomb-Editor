#nullable enable

using System;
using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Lighting.Fog;

/// <summary>Reads the fog of a level from the compiled script of TR4 and TRNG, <c>script.dat</c>.</summary>
/// <remarks>
/// The file has a header, the names of the levels, and the commands of each level. The fog color is one of these commands, also for TRNG. What TRNG adds stands in a block at the end of the file
/// (<see cref="TrngScriptFog"/>), in the order of the levels.
/// </remarks>
internal static class Tr4ScriptFog
{
    // Four extensions of ten letters follow the header.
    private const int HeaderSize = 16;
    private const int ExtensionsSize = 40;

    private const byte Level = 0x81;
    private const byte Title = 0x82;
    private const byte End = 0x83;
    private const byte Fog = 0x8F;

    // The bytes behind each command from 0x80 on. The ones behind the last of them are items for the inventory, which all have the same length.
    private static ReadOnlySpan<byte> ArgumentSizes => [1, 5, 4, 0, 1, 1, 1, 1, 1, 4, 4, 1, 1, 9, 5, 3, 1, 25, 1];

    private const int ItemSize = 14;

    /// <summary>Reads the fog.</summary>
    /// <param name="file">The content of the file.</param>
    /// <param name="query">The level.</param>
    public static LevelFog Read(ReadOnlySpan<byte> file, LevelFogQuery query)
    {
        try
        {
            return ReadLevels(file, query);
        }
        catch (ArgumentOutOfRangeException)
        {
            // The file ends before what it says it has.
            return LevelFog.Unknown;
        }
    }

    private static LevelFog ReadLevels(ReadOnlySpan<byte> file, LevelFogQuery query)
    {
        int levelCount = file.Slice(9, 1)[0];
        int nameCount = file.Slice(10, 1)[0];
        int namesSize = ReadWord(file, 12);

        ReadOnlySpan<byte> nameOffsets = file.Slice(HeaderSize + ExtensionsSize, nameCount * 2);
        ReadOnlySpan<byte> names = file.Slice(HeaderSize + ExtensionsSize + nameOffsets.Length, namesSize);
        ReadOnlySpan<byte> rest = file[(HeaderSize + ExtensionsSize + nameOffsets.Length + namesSize)..];
        ReadOnlySpan<byte> commands = rest.Slice(levelCount * 2, ReadWord(file, 14));

        for (int level = 0; level < levelCount; level++)
        {
            (int name, Vector3? color) = ReadLevel(commands[ReadWord(rest, level * 2)..]);

            if (name < 0 || name >= nameCount || !query.IsNamedWithoutExtension(ReadName(names[ReadWord(nameOffsets, name * 2)..])))
                continue;

            var fog = new LevelFog { Source = LevelFogSource.Script, Color = color };
            return query.Rules.Script == FogScript.TrngScript ? TrngScriptFog.Add(fog, file, level) : fog;
        }

        return new LevelFog { Source = LevelFogSource.NoLevel };
    }

    // The name of a level is an argument of the command that ends its settings.
    private static (int Name, Vector3? Color) ReadLevel(ReadOnlySpan<byte> commands)
    {
        int name = -1;
        Vector3? color = null;

        while (commands.Slice(0, 1)[0] is >= 0x80 and not End)
        {
            int command = commands[0];
            int size = command - 0x80 < ArgumentSizes.Length ? ArgumentSizes[command - 0x80] : ItemSize;
            ReadOnlySpan<byte> arguments = commands.Slice(1, size);

            if (command == Fog)
                color = new Vector3(arguments[0], arguments[1], arguments[2]) / 255.0f;
            else if (command is Level or Title)
                name = arguments[^2];

            commands = commands[(1 + size)..];
        }

        return (name, color);
    }

    private static string ReadName(ReadOnlySpan<byte> text)
    {
        int length = text.IndexOf((byte)0);
        return Encoding.Latin1.GetString(length < 0 ? text : text[..length]);
    }

    private static int ReadWord(ReadOnlySpan<byte> data, int position)
        => BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(position, 2));
}
