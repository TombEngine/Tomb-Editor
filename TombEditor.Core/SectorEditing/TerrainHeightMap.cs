#nullable enable

using System;

namespace TombEditor.SectorEditing;

/// <summary>
/// The random hills that the terrain tool pulls out of the selected sectors. They come from the diamond-square algorithm: each round takes the squares of half the size, sets their middles and the middles
/// of their sides to the average of the heights around plus a random part, and makes the random part smaller.
/// </summary>
public static class TerrainHeightMap
{
    // How much of the random part is lost in each round.
    private const float Loss = 0.5f * 0.9f;

    /// <summary>Makes a height map with at least one height for each corner of a room.</summary>
    /// <param name="sectors">The sectors along the longer side of the room.</param>
    /// <param name="random">The random source.</param>
    /// <returns>A square map, each height a part of the whole height. Its side is a power of two plus one, which the algorithm needs.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="sectors"/> is not positive.</exception>
    public static float[,] Create(int sectors, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sectors);

        int last = 1;

        while (last < sectors)
            last *= 2;

        var map = new float[last + 1, last + 1];
        float range = 1.0f;

        for (int side = last; side > 1; side /= 2)
        {
            SetMiddles(map, side, range, random);
            SetSides(map, side / 2, range, random);
            range -= range * Loss;
        }

        // No round sets the first corner, so it gets the height between its neighbours.
        map[0, 0] = (map[0, 1] + map[1, 0]) / 2.0f;

        return map;
    }

    // The middle of each square, from its four corners.
    private static void SetMiddles(float[,] map, int side, float range, Random random)
    {
        int last = map.GetLength(0) - 1;
        int half = side / 2;

        for (int x = 0; x < last; x += side)
        {
            for (int y = 0; y < last; y += side)
            {
                float average = map[x, y];

                average += map[x + side, y];
                average += map[x, y + side];
                average += map[x + side, y + side];
                map[x + half, y + half] = average / 4.0f + Offset(range, random);
            }
        }
    }

    // The middle of each side, from the two ends of the side and the middles of the two squares that meet there. At the edge of the map the square of the opposite edge counts.
    private static void SetSides(float[,] map, int half, float range, Random random)
    {
        int last = map.GetLength(0) - 1;
        int side = half * 2;

        for (int x = 0; x < last; x += half)
        {
            for (int y = (x + half) % side; y < last; y += side)
            {
                float average = map[(x - half + last) % last, y];

                average += map[(x + half) % last, y];
                average += map[x, (y + half) % last];
                average += map[x, (y - half + last) % last];
                average = average / 4.0f + Offset(range, random);
                map[x, y] = average + range;

                if (x == 0)
                    map[last, y] = average;

                if (y == 0)
                    map[x, last] = average;
            }
        }
    }

    private static float Offset(float range, Random random)
        => ((float)random.NextDouble() - 0.5f) * (2.0f * range);
}
