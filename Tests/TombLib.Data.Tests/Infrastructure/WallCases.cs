namespace TombLib.Data.Tests.Infrastructure;

/// <summary>
/// Every wall that the heights of two sectors can make. The wall code only compares heights at the same end with each other, so of the endless number of heights only their order at each
/// end counts: which is above, below or level with which. All pairs of the orders of the two ends are all walls.
/// </summary>
internal static class WallCases
{
    /// <summary>
    /// Gets every order of the heights at one end that a sector can have: the floor in front is not above the ceiling in front, the floor not above the ceiling, each extra floor split not
    /// above the one before it, and each extra ceiling split not below the one before it. The heights are the whole numbers from 0 with none left out.
    /// </summary>
    /// <param name="floorSplits">The number of extra floor splits.</param>
    /// <param name="ceilingSplits">The number of extra ceiling splits.</param>
    /// <param name="splitsInOrder">Whether the extra splits keep their order; otherwise they are at any height.</param>
    public static List<WallEnd> OrdersOfOneEnd(int floorSplits, int ceilingSplits, bool splitsInOrder = true)
    {
        var orders = new List<WallEnd>();
        var heights = new int[4 + floorSplits + ceilingSplits];

        Choose(0);
        orders.Sort(static (left, right) => left.Sum.CompareTo(right.Sum));

        return orders;

        void Choose(int index)
        {
            if (index == heights.Length)
            {
                if (heights.Distinct().Count() == heights.Max() + 1)
                    orders.Add(new WallEnd(heights[0], heights[1], heights[2], heights[3], heights[4..(4 + floorSplits)], heights[(4 + floorSplits)..]));

                return;
            }

            for (int height = 0; height < heights.Length; height++)
            {
                heights[index] = height;

                if (IsAllowed(index))
                    Choose(index + 1);
            }
        }

        bool IsAllowed(int index)
        {
            if (index is 1 or 3)
                return heights[index] >= heights[index - 1];

            if (index < 4 || !splitsInOrder)
                return true;

            if (index < 4 + floorSplits)
                return heights[index] <= heights[index == 4 ? 2 : index - 1];

            return heights[index] >= heights[index == 4 + floorSplits ? 3 : index - 1];
        }
    }

    /// <summary>Gets whether the heights can meet at an end of a wall of a kind. The halves of a step do not cross, and the step stands between the floor and the ceiling.</summary>
    public static bool IsPossible(WallKind kind, WallEnd end) => kind switch
    {
        WallKind.DiagonalFloorStep => end.FrontFloor <= end.Floor && end.FrontCeiling == end.Ceiling,
        WallKind.DiagonalCeilingStep => end.FrontCeiling >= end.Ceiling && end.FrontFloor == end.Floor,
        _ => true
    };

    /// <summary>Checks the walls of a kind and fails with the lowest one that has a fault.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="floorSplits">The number of extra floor splits.</param>
    /// <param name="ceilingSplits">The number of extra ceiling splits.</param>
    /// <param name="every">Checks every wall, or only one of so many, spread over all pairs of orders.</param>
    /// <param name="splitsInOrder">Whether the extra splits keep their order; otherwise they are at any height.</param>
    public static void AssertNoFault(WallKind kind, int floorSplits, int ceilingSplits, int every = 1, bool splitsInOrder = true)
    {
        List<WallEnd> ends = OrdersOfOneEnd(floorSplits, ceilingSplits, splitsInOrder);
        ends.RemoveAll(end => !IsPossible(kind, end));

        var gate = new object();
        long walls = 0, faults = 0;
        (WallCase Wall, string Fault)? lowest = null;

        Parallel.For(0, ends.Count, start =>
        {
            for (int end = start % every; end < ends.Count; end += every)
            {
                var wall = new WallCase(kind, ends[start], ends[end]);
                string? fault = wall.FindFault();

                Interlocked.Increment(ref walls);

                if (fault is null)
                    continue;

                lock (gate)
                {
                    faults++;

                    if (lowest is not { } found || Sum(wall) < Sum(found.Wall))
                        lowest = (wall, fault);
                }
            }
        });

        Assert.IsTrue(walls > 0, "No wall was checked.");
        Assert.IsNull(lowest, $"{faults} of {walls} walls have a fault. The lowest has {lowest?.Fault}. {lowest?.Wall}.");

        static int Sum(WallCase wall)
            => wall.Start.Sum + wall.End.Sum;
    }
}
