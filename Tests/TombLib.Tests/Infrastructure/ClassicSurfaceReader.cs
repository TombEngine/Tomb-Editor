namespace TombLib.Tests.Infrastructure;

/// <summary>
/// Reads the collision of a floor or ceiling from classic floor data the way the engine does (ported from TRX: <c>Room_ReadTriangulation</c> and
/// <c>M_DecodeSplit</c> in <c>game/rooms/floor_data.c</c>, <c>M_GetSplitTilt</c>, <c>M_GetTiltShift</c> and <c>M_GetUnsplitSurfaceHeight</c> in
/// <c>game/rooms/geometry.c</c>), so a test can compare it with the geometry the editor draws. Heights are in clicks, upward, relative to the room.
/// </summary>
internal static class ClassicSurfaceReader
{
    private const int FloorTilt = 0x02;
    private const int CeilingTilt = 0x03;

    /// <summary>Gets the height of a surface at a point of the sector, as seen from the triangle that contains another point.</summary>
    /// <param name="surfaceHeight">The floor or ceiling height of the compiled sector, in clicks, downward (as the sector stores it).</param>
    /// <param name="floorData">The floor data the compiler wrote for this surface alone: nothing, a tilt, or a triangulation.</param>
    /// <param name="isCeiling">Whether the surface is the ceiling.</param>
    /// <param name="x">The point on X, from 0 (negative X edge of the sector) to 1 (positive X edge).</param>
    /// <param name="z">The point on Z, from 0 (negative Z edge) to 1 (positive Z edge).</param>
    /// <param name="insideX">A point inside the triangle to read, on X, from 0 to 1.</param>
    /// <param name="insideZ">A point inside the triangle to read, on Z, from 0 to 1.</param>
    /// <returns>The height in clicks, upward.</returns>
    public static float HeightAt(int surfaceHeight, IReadOnlyList<ushort> floorData, bool isCeiling, float x, float z, float insideX, float insideZ)
    {
        if (floorData.Count == 0)
            return -surfaceHeight;

        int function = floorData[0] & 0x1f;

        if (function is FloorTilt or CeilingTilt)
        {
            int tiltX = (sbyte)(floorData[1] & 0xff);
            int tiltZ = (short)floorData[1] >> 8;
            return -(surfaceHeight + TiltShift(tiltX, tiltZ, x, z, isCeiling));
        }

        int h1 = DecodeSplit((floorData[0] >> 5) & 0x1f);
        int h2 = DecodeSplit((floorData[0] >> 10) & 0x1f);
        int[] t = new int[4];

        for (int i = 0; i < 4; i++)
            t[i] = ((floorData[1] >> (i * 4)) & 0xf) * (isCeiling ? -1 : 1);

        bool northWestToSouthEast = function is 0x07 or 0x09 or 0x0b or 0x0c or 0x0f or 0x10;
        bool firstTriangle = northWestToSouthEast ? insideX > 1.0f - insideZ : insideX > insideZ;
        int shift = firstTriangle ? h1 : h2;
        int splitTiltZ = firstTriangle ? t[3] - t[0] : t[2] - t[1];

        // Each triangle takes its slope on X from one pair of corner values: the pair is swapped on a ceiling and between the two splits.
        bool firstPair = firstTriangle != northWestToSouthEast != isCeiling;
        int splitTiltX = firstPair ? t[0] - t[1] : t[3] - t[2];

        return -(surfaceHeight + shift + TiltShift(splitTiltX, splitTiltZ, x, z, isCeiling));
    }

    private static int DecodeSplit(int value)
        => (value & 0x10) != 0 ? value | ~0xf : value;

    // M_NEG_TILT and M_POS_TILT, in clicks for a point given as a fraction of the sector.
    private static float Negative(int tilt, float fraction)
        => tilt * fraction;

    private static float Positive(int tilt, float fraction)
        => tilt * (1.0f - fraction);

    private static float TiltShift(int tiltX, int tiltZ, float x, float z, bool isCeiling)
    {
        if (isCeiling)
        {
            float shiftZ = tiltZ < 0 ? Negative(tiltZ, z) : -Positive(tiltZ, z);
            float shiftX = tiltX < 0 ? Positive(tiltX, x) : -Negative(tiltX, x);
            return shiftZ + shiftX;
        }

        float floorShiftZ = tiltZ < 0 ? -Negative(tiltZ, z) : Positive(tiltZ, z);
        float floorShiftX = tiltX < 0 ? -Negative(tiltX, x) : Positive(tiltX, x);
        return floorShiftZ + floorShiftX;
    }
}
