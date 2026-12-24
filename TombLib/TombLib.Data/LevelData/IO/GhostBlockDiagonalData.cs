#nullable enable

using System.IO;
using TombLib.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.IO;

/// <summary>
/// The diagonals of a ghost block in a project file (<see cref="Prj2Chunks.ObjectGhostBlockDiagonal"/>): a number with flags and, for each step half that has offsets of its own, its two offsets on
/// the diagonal. The offsets of the main half and of the opposite corner are the ones of the four corners, which every version reads. The flags:
/// <list type="bullet">
/// <item>bits 0 to 2: the <see cref="DiagonalSplit"/> of the floor;</item>
/// <item>bits 3 to 5: that of the ceiling;</item>
/// <item>bit 6: the step half of the floor has offsets of its own, bit 7: that of the ceiling;</item>
/// <item>bit 8: the main half is a wall.</item>
/// </list>
/// The number is 0 for a ghost block without a diagonal.
/// </summary>
internal static class GhostBlockDiagonalData
{
    private const int CeilingShift = 3;
    private const long SplitMask = 0x7;
    private const long FloorStepHalf = 1 << 6;
    private const long CeilingStepHalf = 1 << 7;
    private const long WallHalf = 1 << 8;
    private const long KnownFlags = 0x1FF;

    /// <summary>Writes the diagonals of a ghost block.</summary>
    /// <param name="writer">The writer of the chunk, behind the id of the object.</param>
    /// <param name="ghostBlock">The ghost block.</param>
    public static void Write(BinaryWriterFast writer, GhostBlockInstance ghostBlock)
    {
        LEB128.Write(writer, (long)ghostBlock.Floor.DiagonalSplit | ((long)ghostBlock.Ceiling.DiagonalSplit << CeilingShift)
            | (HasStepHalf(ghostBlock.Floor) ? FloorStepHalf : 0) | (HasStepHalf(ghostBlock.Ceiling) ? CeilingStepHalf : 0)
            | (ghostBlock.HasWallHalf ? WallHalf : 0));

        WriteStepHalf(writer, ghostBlock.Floor);
        WriteStepHalf(writer, ghostBlock.Ceiling);
    }

    /// <summary>Reads the diagonals of a ghost block whose offsets of the four corners are read already.</summary>
    /// <param name="reader">The reader of the chunk, behind the id of the object.</param>
    /// <param name="ghostBlock">The ghost block that gets them.</param>
    /// <returns><see langword="false"/> when there is more in the data than this version knows; the ghost block then has the part that it does know.</returns>
    public static bool Read(BinaryReader reader, GhostBlockInstance ghostBlock)
    {
        long flags = LEB128.ReadLong(reader);
        SectorSurface floor = ghostBlock.Floor;
        SectorSurface ceiling = ghostBlock.Ceiling;
        bool isKnown = (flags & ~KnownFlags) == 0;

        isKnown &= ReadSplit(flags, ref floor);
        isKnown &= ReadSplit(flags >> CeilingShift, ref ceiling);

        ReadStepHalf(reader, (flags & FloorStepHalf) != 0, ref floor);
        ReadStepHalf(reader, (flags & CeilingStepHalf) != 0, ref ceiling);

        bool hasWallHalf = (flags & WallHalf) != 0;

        if (hasWallHalf && (floor.DiagonalSplit == DiagonalSplit.None || floor.DiagonalSplit != ceiling.DiagonalSplit))
        {
            hasWallHalf = false;
            isKnown = false;
        }

        ghostBlock.SetShape(floor, ceiling, hasWallHalf);
        return isKnown;
    }

    private static bool HasStepHalf(SectorSurface offsets)
        => offsets.DiagonalSplit != DiagonalSplit.None && offsets.StepHalfDetached;

    private static void WriteStepHalf(BinaryWriterFast writer, SectorSurface offsets)
    {
        if (!HasStepHalf(offsets))
            return;

        (int atLowXEnd, int atHighXEnd) = offsets.GetStepDiagonal();
        LEB128.Write(writer, atLowXEnd);
        LEB128.Write(writer, atHighXEnd);
    }

    private static bool ReadSplit(long flags, ref SectorSurface offsets)
    {
        var split = (DiagonalSplit)(flags & SplitMask);

        if (split > DiagonalSplit.XnZn)
            return false;

        offsets.DiagonalSplit = split;
        return true;
    }

    private static void ReadStepHalf(BinaryReader reader, bool isThere, ref SectorSurface offsets)
    {
        if (!isThere)
            return;

        int atLowXEnd = LEB128.ReadInt(reader);
        int atHighXEnd = LEB128.ReadInt(reader);

        if (offsets.DiagonalSplit != DiagonalSplit.None)
            offsets.SetStepDiagonal(atLowXEnd, atHighXEnd);
    }
}
