#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;
using TombLib.Wad.SkeletonEditing;

namespace WadTool.Operations;

/// <summary>Tells whether the links of the bones of a moveable make one tree.</summary>
internal static class WadSkeletonCheck
{
    /// <summary>Describes what is wrong with the links.</summary>
    /// <param name="links">The links of the bones, in the order of the bones.</param>
    /// <returns>The problem as the end of a sentence, or <see langword="null"/> when there is none.</returns>
    public static string? FindProblem(IReadOnlyList<WadLinkOpcode> links)
    {
        // More PUSH than POP is fine; the opposite leaks into previous moveables in the list.
        if (links.Count(static link => link == WadLinkOpcode.Pop) > links.Count(static link => link == WadLinkOpcode.Push))
            return "you have added more POP than PUSH";

        // The first bone is the root.
        return SkeletonEdits.GetParents(links).Skip(1).Any(static parent => parent is null) ? "you must have a single bone as root" : null;
    }
}
