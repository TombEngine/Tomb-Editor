#nullable enable

using System;

namespace TombLib.Wad;

/// <summary>
/// The vertices of a skinned mesh (such as LARA_SKIN) that the legacy engines can connect to the skin joints. A joint
/// connects only to the vertices up to an index that depends on the number of vertices in the mesh; the connection
/// vertices are remapped below it. TombEngine has no such limit.
/// </summary>
public static class SkinJointVertexLimit
{
    private const int BlockSize = 256;
    private const int HighestIndex = 127;

    /// <summary>Gets the highest vertex index that a legacy engine connects to a skin joint.</summary>
    /// <remarks>
    /// The limit is the size of the last block of 256 vertices minus one, and never above 127. A mesh of 327 vertices has
    /// a last block of 71 vertices, so a joint connects only to its vertices 0 to 70; a mesh of up to 256 vertices, or of
    /// an exact multiple of 256, has a full last block and keeps the limit of 127. For the background, see
    /// https://www.tombraiderforums.com/showthread.php?t=132749.
    /// </remarks>
    /// <param name="vertexCount">The number of vertices in the mesh.</param>
    /// <returns>The highest vertex index that connects to a joint.</returns>
    public static int GetHighestSafeIndex(int vertexCount)
    {
        if (vertexCount <= BlockSize)
            return HighestIndex;

        int lastBlockSize = ((vertexCount - 1) % BlockSize) + 1;
        return Math.Min(lastBlockSize - 1, HighestIndex);
    }
}
