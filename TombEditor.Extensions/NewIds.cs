using System.Threading;

namespace TombEditor.Extensions;

/// <summary>
/// Counts the numbers of new rooms and objects. They are below zero, and the ones that the editor gives are above it, so the two never meet.
/// </summary>
internal static class NewIds
{
    private static long s_last;

    /// <summary>Gets a number that was never given before.</summary>
    /// <returns>The number.</returns>
    public static long Next()
        => Interlocked.Decrement(ref s_last);
}
