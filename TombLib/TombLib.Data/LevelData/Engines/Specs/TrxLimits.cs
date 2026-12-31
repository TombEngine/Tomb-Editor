#nullable enable

using System.Collections.Generic;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>
/// The limits of TRX. Each game names all of them, also those that are the same as in its classic game, so that a limit of a classic game never reaches TRX. Only the number of overlaps stands in the
/// catalogs of TRX.
/// </summary>
internal static class TrxLimits
{
    // Counts of the level file are numbers with a sign in TRX (File_ReadCountS16 in core/file.c): a higher one reads as negative, and the file is refused.
    private const int HighestCount = short.MaxValue;

    public static IReadOnlyDictionary<Limit, int> OfTr1X { get; } = new Dictionary<Limit, int>(Shared())
    {
        [Limit.TexPageSize] = 256,
        [Limit.SoundBitsPerSample] = 8,
        [Limit.SoundSampleRate] = 22050,
        [Limit.SoundMapSize] = 256,
        [Limit.BoxLimit] = 32768,
        [Limit.BoxMinCount] = 2
    };

    public static IReadOnlyDictionary<Limit, int> OfTr2X { get; } = new Dictionary<Limit, int>(Shared())
    {
        [Limit.SoundBitsPerSample] = 16,
        [Limit.SoundSampleRate] = 11025,
        [Limit.SoundMapSize] = 370,
        [Limit.BoxLimit] = 32768,
        [Limit.BoxMinCount] = 1
    };

    public static IReadOnlyDictionary<Limit, int> OfTr3X { get; } = new Dictionary<Limit, int>(Shared())
    {
        [Limit.SoundBitsPerSample] = 16,
        [Limit.SoundSampleRate] = 22050,
        [Limit.SoundMapSize] = 370,

        // The box of a sector has 11 bits in the level file of TR3.
        [Limit.BoxLimit] = 2048,
        [Limit.BoxMinCount] = 1
    };

    private static Dictionary<Limit, int> Shared() => new()
    {
        // The engine has no number for the pages, the graphics card decides. A texture info names its page with 15 bits, and a face its texture info too.
        [Limit.TexPages] = 32768,
        [Limit.TexInfos] = 32768,
        [Limit.SoundSampleSize] = 256,
        [Limit.SoundSampleCount] = 1000,

        // MAX_ITEMS in game/items/const.h: a level with more is refused. Saved games hold as many.
        [Limit.ItemMaxCount] = 10240,
        [Limit.ItemSafeCount] = 10240,
        [Limit.RoomVertexCount] = HighestCount,

        // The engine counts the faces with four and with three corners apart.
        [Limit.RoomFaceCount] = HighestCount,
        [Limit.RoomLightCount] = HighestCount,
        [Limit.RoomDimensions] = 32,

        // MAX_ROOMS in game/rooms/const.h.
        [Limit.RoomMaxCount] = 1024,

        // What fits in the byte of a sector. The portals to the rooms above it stand beside the level file.
        [Limit.RoomSafeCount] = 255,
        [Limit.FloorHeight] = 127,
        [Limit.WorldDimensions] = 100
    };
}
