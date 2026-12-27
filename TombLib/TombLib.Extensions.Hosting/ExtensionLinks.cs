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
    /// Gets the extensions in the order in which they start.
    /// </summary>
    /// <returns>All extensions in their own order, except that each giver comes before those that use it.</returns>
    public IReadOnlyList<FoundExtension> GetGiversFirst()
    {
        var ordered = new List<FoundExtension>();
        var visited = new HashSet<FoundExtension>();

        foreach (FoundExtension extension in extensions)
            Add(extension);

        return ordered;

        void Add(FoundExtension extension)
        {
            if (!visited.Add(extension))
                return;

            foreach (FoundExtension giver in GetUses(extension).Select(use => Find(use.Id)).OfType<FoundExtension>())
                Add(giver);

            ordered.Add(extension);
        }
    }

    /// <summary>
    /// Finds out what an extension cannot use.
    /// </summary>
    /// <param name="user">The extension, which need not be turned on.</param>
    /// <returns>The problems, those of optional givers included; none when all givers can be used.</returns>
    public IReadOnlyList<ExtensionLinkProblem> FindProblems(FoundExtension user)
        => FindCircle(user) is { } circle ? [circle] : [.. GetUses(user).Select(FindProblem).OfType<ExtensionLinkProblem>()];

    /// <summary>
    /// Finds the extensions that an extension can use.
    /// </summary>
    /// <param name="user">The extension.</param>
    /// <returns>The givers without a problem.</returns>
    public IReadOnlyList<FoundExtension> FindGivers(FoundExtension user)
        => [.. GetUses(user).Where(use => FindProblem(use) is null).Select(use => Find(use.Id)).OfType<FoundExtension>()];

    /// <summary>
    /// Finds the extensions that are turned on and do not start without another one, also when an extension between the two needs it.
    /// </summary>
    /// <param name="giver">The other one.</param>
    /// <returns>The extensions. Those for which it is optional are not among them.</returns>
    public IReadOnlyList<FoundExtension> FindThoseThatNeed(FoundExtension giver)
        => [.. extensions.Where(extension => extension != giver && getState(extension) is ExtensionState.TurnedOn && Needs(extension, giver, []))];

    private bool Needs(FoundExtension user, FoundExtension giver, HashSet<FoundExtension> visited)
        => GetUses(user).Where(static use => !use.IsOptional).Select(use => Find(use.Id)).OfType<FoundExtension>()
            .Any(other => other == giver || (visited.Add(other) && Needs(other, giver, visited)));

    private ExtensionLinkProblem? FindProblem(ExtensionUse use)
    {
        if (Find(use.Id) is not { } giver)
            return new(ExtensionLinkProblemKind.Missing, use, []);

        ExtensionLinkProblemKind? kind = FindProblem(use, giver);

        if (kind is null && FindProblems(giver).Any(static problem => problem.KeepsFromStarting))
            kind = ExtensionLinkProblemKind.CannotStart;

        return kind is { } found ? new(found, use, [giver]) : null;
    }

    // What is wrong with the giver itself, apart from those that it uses. What the user cannot solve by turning it on comes first.
    private ExtensionLinkProblemKind? FindProblem(ExtensionUse use, FoundExtension giver)
    {
        if (giver.Problem is not null)
            return ExtensionLinkProblemKind.CannotStart;

        VersionFit fit = Version.TryParse(giver.Manifest?.Version, out Version? version) ? ExtensionCompatibility.Compare(use.Version, version) : VersionFit.TooOld;

        return (fit, getState(giver)) switch
        {
            (VersionFit.TooOld, _) => ExtensionLinkProblemKind.TooOld,
            (VersionFit.TooNew, _) => ExtensionLinkProblemKind.TooNew,
            (_, ExtensionState.Failed) => ExtensionLinkProblemKind.Failed,
            (_, ExtensionState.TurnedOff) => ExtensionLinkProblemKind.TurnedOff,
            _ => null
        };
    }

    private ExtensionLinkProblem? FindCircle(FoundExtension start)
    {
        var visited = new HashSet<FoundExtension>();

        if (Follow(start) is not { } circle)
            return null;

        FoundExtension next = circle.ElementAtOrDefault(1) ?? start;

        return new(ExtensionLinkProblemKind.Circle, GetUses(start).First(use => Find(use.Id) == next), circle);

        // The extensions from the given one to the last before the start, or null when no way leads back. A giver that cannot be used anyway closes no circle.
        IReadOnlyList<FoundExtension>? Follow(FoundExtension extension)
        {
            foreach (ExtensionUse use in GetUses(extension))
            {
                if (Find(use.Id) is not { } giver || FindProblem(use, giver) is not null)
                    continue;

                if (giver == start)
                    return [extension];

                if (visited.Add(giver) && Follow(giver) is { } rest)
                    return [extension, .. rest];
            }

            return null;
        }
    }

    private FoundExtension? Find(string id)
        => extensions.FirstOrDefault(extension => string.Equals(extension.Manifest?.Id, id, StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<ExtensionUse> GetUses(FoundExtension extension)
        => extension.Manifest?.Uses ?? [];
}
