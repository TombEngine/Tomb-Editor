#nullable enable

namespace TombLib.LevelData.Compilers;

/// <summary>
/// The word of a sector that names its box and holds its footstep sound, in the files that share it (<see cref="ClassicFileFormat.SharesBoxWithFootStepSound"/>): the sound has the low four bits,
/// the box the eleven above them.
/// </summary>
internal static class SectorBoxWord
{
    /// <summary>The number that stands for no box.</summary>
    public const int NoBox = 0x7FF;

    private const int SoundBits = 4;
    private const int SoundMask = 0x0F;

    /// <summary>Gives a word another box and keeps its footstep sound.</summary>
    /// <param name="word">The word.</param>
    /// <param name="box">The number of the box, or <see cref="NoBox"/>.</param>
    /// <returns>The word with the box.</returns>
    public static ushort WithBox(ushort word, int box)
        => (ushort)((word & SoundMask) | (box << SoundBits));

    /// <summary>Gets the box of a word.</summary>
    /// <param name="word">The word.</param>
    /// <returns>The number of the box, or <see cref="NoBox"/>.</returns>
    public static ushort BoxOf(ushort word)
        => (ushort)((word >> SoundBits) & NoBox);
}
