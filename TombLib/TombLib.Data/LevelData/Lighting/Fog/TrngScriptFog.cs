#nullable enable

using System;
using System.Buffers.Binary;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Lighting.Fog;

/// <summary>Reads what the script of TRNG says about the fog, beside the color that <see cref="Tr4ScriptFog"/> has read.</summary>
/// <remarks>
/// The block is made of words. Its fields begin with their length and their type. The ones of the options and of a level hold commands: a word with the number of the command in the high byte and the
/// number of its arguments in the low one, then the arguments.
/// </remarks>
internal static class TrngScriptFog
{
    private const uint BlockMark = 0x454C474E; // "NGLE"
    private const ushort BlockStart = 0x474E; // "NG"
    private const int OptionsField = 0x800B;
    private const int LevelField = 0x800C;

    private const int LevelFarView = 3;
    private const int FogRange = 4;
    private const int WorldFarView = 5;
    private const int LevelFlags = 201;

    private const int ForcesBulbsOn = 4;
    private const int ForcesBulbsOff = 8;

    // The word for an argument that the script leaves out.
    private const int Ignored = -1;
    private const int MaxFarView = 127;

    /// <summary>Gives the fog with what the block adds.</summary>
    /// <param name="fog">The fog of the level so far.</param>
    /// <param name="file">The content of the file.</param>
    /// <param name="level">The number of the level. The title is the first one.</param>
    /// <exception cref="ArgumentOutOfRangeException">The file ends before what it says it has.</exception>
    public static LevelFog Add(LevelFog fog, ReadOnlySpan<byte> file, int level)
    {
        if (file.Length < 10 || BinaryPrimitives.ReadUInt32LittleEndian(file[^8..]) != BlockMark)
            return fog;

        ReadOnlySpan<byte> block = file[^checked((int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(file[^4..]), int.MaxValue))..];

        if (ReadWord(block, 0) != BlockStart)
            return fog;

        ReadOnlySpan<byte> options = FindField(block, OptionsField, 0);
        ReadOnlySpan<byte> settings = FindField(block, LevelField, level);
        ReadOnlySpan<byte> range = FindCommand(settings, FogRange, 2);
        ReadOnlySpan<byte> flags = FindCommand(settings, LevelFlags, 1);
        float farView = GetFarView(FindFarView(options, WorldFarView), FindFarView(settings, LevelFarView));

        // The range may begin behind the camera, so its words have a sign.
        int start = range.IsEmpty ? Ignored : ReadSignedWord(range, 0);
        int end = range.IsEmpty ? Ignored : ReadSignedWord(range, 1);
        float last = end == Ignored ? farView : end;

        return fog with
        {
            // Without a range the fog may begin behind a near far view, where it then is complete at once.
            Range = (Math.Min(start == Ignored ? FogRules.ClassicStart : start, last), last),
            ForcesBulbs = flags.IsEmpty ? null : (ReadWord(flags, 0) & (ForcesBulbsOn | ForcesBulbsOff)) switch
            {
                ForcesBulbsOn => true,
                ForcesBulbsOff => false,
                _ => null
            }
        };
    }

    // The far view of a level must not be larger than the one of the game, which is 20 when the script does not say it. Otherwise the game ignores it.
    private static float GetFarView(int? world, int? level)
    {
        float limit = world ?? FogRules.ClassicEnd;
        return level <= limit ? level.Value : limit;
    }

    private static int? FindFarView(ReadOnlySpan<byte> commands, int command)
        => FindCommand(commands, command, 1) is { IsEmpty: false } arguments && ReadSignedWord(arguments, 0) is >= 1 and <= MaxFarView and var sectors ? sectors : null;

    // Gives the content of the n-th field of a type.
    private static ReadOnlySpan<byte> FindField(ReadOnlySpan<byte> block, int type, int number)
    {
        ReadOnlySpan<byte> rest = block[2..];

        while (rest.Length >= 2 && ReadWord(rest, 0) is not 0 and var length)
        {
            int header = 2;

            if ((length & 0x8000) != 0)
            {
                length = ((length & 0x7FFF) << 16) | ReadWord(rest, 1);
                header = 3;
            }

            // The last eight bytes of the block are its end and no field.
            if (length < header || length * 2 > rest.Length)
                break;

            if (ReadWord(rest, header - 1) == type && number-- == 0)
                return rest[(header * 2)..(length * 2)];

            rest = rest[(length * 2)..];
        }

        return default;
    }

    // Gives the arguments of a command. The last one counts when it stands there twice.
    private static ReadOnlySpan<byte> FindCommand(ReadOnlySpan<byte> commands, int command, int argumentCount)
    {
        ReadOnlySpan<byte> found = default;

        while (commands.Length >= 2 && (ReadWord(commands, 0) & 0xFF) is not 0 and var count && (count + 1) * 2 <= commands.Length)
        {
            if (ReadWord(commands, 0) >> 8 == command && count >= argumentCount)
                found = commands.Slice(2, count * 2);

            commands = commands[((count + 1) * 2)..];
        }

        return found;
    }

    private static int ReadWord(ReadOnlySpan<byte> data, int index)
        => BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(index * 2, 2));

    private static int ReadSignedWord(ReadOnlySpan<byte> data, int index)
        => BinaryPrimitives.ReadInt16LittleEndian(data.Slice(index * 2, 2));
}
