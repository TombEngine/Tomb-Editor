using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Which extensions work with each other: the order in which they start, and what keeps one from using another. All of it stands in the description files, so no code of an extension runs.
/// </summary>
/// <param name="extensions">The extensions that were found.</param>
/// <param name="getState">Tells whether an extension is turned on. It is asked at each question, so the answers follow a start or a choice of the user.</param>
public sealed class ExtensionLinks(IReadOnlyList<FoundExtension> extensions, Func<FoundExtension, ExtensionState> getState)
{
    /// <summary>
    /// Gets the extensions in the order in which they start, each with the givers that it gets.
    /// </summary>
    /// <returns>All extensions in their own order, except that each giver comes before those that get it.</returns>
    public IReadOnlyList<(FoundExtension Extension, IReadOnlyList<FoundExtension> Givers)> GetGiversFirst()
    {
        var plan = new ExtensionLinkPlan(extensions, getState);
        var ordered = new List<(FoundExtension, IReadOnlyList<FoundExtension>)>();
        var visited = new HashSet<FoundExtension>();

        foreach (FoundExtension extension in extensions)
            Add(extension);

        return ordered;

        void Add(FoundExtension extension)
        {
            if (!visited.Add(extension))
                return;

            IReadOnlyList<FoundExtension> givers = plan.GetGivers(extension);

            foreach (FoundExtension giver in givers)
                Add(giver);

            ordered.Add((extension, givers));
        }
    }

    /// <summary>
    /// Finds out what an extension cannot use.
    /// </summary>
    /// <param name="user">The extension. When it is off, the answer is the one for when it is turned on.</param>
    /// <returns>The problems, those of optional givers included; none when all givers can be used.</returns>
    public IReadOnlyList<ExtensionLinkProblem> FindProblems(FoundExtension user)
        => new ExtensionLinkPlan(extensions, extension => extension == user ? ExtensionState.TurnedOn : getState(extension)).GetProblems(user);

    /// <summary>
    /// Finds the extensions that are turned on and do not start without another one, also when an extension between the two needs it.
    /// </summary>
    /// <param name="giver">The other one.</param>
    /// <returns>The extensions. Those for which it is optional are not among them.</returns>
    public IReadOnlyList<FoundExtension> FindThoseThatNeed(FoundExtension giver)
        => [.. extensions.Where(extension => extension != giver && getState(extension) is ExtensionState.TurnedOn && Needs(extension, giver, []))];

    private bool Needs(FoundExtension user, FoundExtension giver, HashSet<FoundExtension> visited)
        => (user.Manifest?.Uses ?? []).Where(static use => !use.IsOptional)
            .SelectMany(use => extensions.Where(extension => string.Equals(extension.Manifest?.Id, use.Id, StringComparison.OrdinalIgnoreCase)))
            .Any(other => other == giver || (visited.Add(other) && Needs(other, giver, visited)));
}
