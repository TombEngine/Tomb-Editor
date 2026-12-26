#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Flybys;

/// <summary>A flyby sequence of a level: its cameras in the order in which the game plays them, and what is wrong with their numbers.</summary>
/// <param name="Sequence">The number of the sequence.</param>
/// <param name="Cameras">The cameras, by number; cameras with the same number keep the order of the rooms.</param>
/// <param name="DuplicateNumbers">The numbers that more than one camera has; the game plays only one of them.</param>
/// <param name="MissingNumbers">The numbers between 0 and the highest number that no camera has.</param>
public sealed record FlybySequence(int Sequence, IReadOnlyList<FlybyCameraInstance> Cameras, IReadOnlyList<int> DuplicateNumbers, IReadOnlyList<int> MissingNumbers);

/// <summary>
/// Groups the flyby cameras of a level into their sequences. The game plays a sequence by the numbers of its cameras, from the lowest; two cameras with one number in one sequence make the
/// classic compiler warn (<c>LevelData/Compilers/LevelCompilerClassicTR.cs</c>, <c>BuildCamerasAndSinks</c>), and a gap in the numbers is reported so an agent can tell a sequence that it built in
/// parts from one that it finished.
/// </summary>
public static class FlybySequences
{
    /// <summary>Lists the flyby sequences of a level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The sequences by number.</returns>
    public static IReadOnlyList<FlybySequence> Of(Level level)
    {
        IEnumerable<FlybyCameraInstance> cameras = level.ExistingRooms.SelectMany(static room => room.Objects.OfType<FlybyCameraInstance>());

        return [.. cameras.GroupBy(static camera => (int)camera.Sequence).OrderBy(static group => group.Key).Select(static group => Describe(group.Key, group))];
    }

    /// <summary>Finds one flyby sequence of a level.</summary>
    /// <param name="level">The level.</param>
    /// <param name="sequence">The number of the sequence.</param>
    /// <returns>The sequence, or <see langword="null"/> when no camera has its number.</returns>
    public static FlybySequence? Find(Level level, int sequence)
        => Of(level).FirstOrDefault(found => found.Sequence == sequence);

    /// <summary>Tells the number that a camera appended to a sequence gets: one more than the highest number of the sequence, or 0 for a new sequence.</summary>
    /// <param name="level">The level.</param>
    /// <param name="sequence">The number of the sequence.</param>
    /// <returns>The number.</returns>
    public static int NextNumber(Level level, int sequence)
        => Find(level, sequence) is { Cameras.Count: > 0 } found ? found.Cameras.Max(static camera => (int)camera.Number) + 1 : 0;

    private static FlybySequence Describe(int sequence, IEnumerable<FlybyCameraInstance> cameras)
    {
        FlybyCameraInstance[] ordered = [.. cameras.OrderBy(static camera => camera.Number)];
        int[] duplicates = [.. ordered.GroupBy(static camera => (int)camera.Number).Where(static group => group.Count() > 1).Select(static group => group.Key)];
        HashSet<int> used = [.. ordered.Select(static camera => (int)camera.Number)];
        int highest = ordered.Length == 0 ? -1 : ordered[^1].Number;
        int[] missing = [.. Enumerable.Range(0, highest + 1).Where(number => !used.Contains(number))];

        return new FlybySequence(sequence, ordered, duplicates, missing);
    }
}
