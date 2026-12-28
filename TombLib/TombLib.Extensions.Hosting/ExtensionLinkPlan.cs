using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Decides for one state of the switches which extensions run and which givers each of them gets.
/// </summary>
/// <remarks>
/// What an extension needs comes first: one whose giver does not run does not run either, and extensions that need each other in a circle are refused. The optional links are added after that, by
/// the ids of the extensions. One that would close a circle is left out, because one of the extensions has to start first. So as many extensions as possible run, and the answer does not
/// depend on the order in which they were found.
/// </remarks>
internal sealed class ExtensionLinkPlan
{
    private readonly IReadOnlyList<FoundExtension> _extensions;
    private readonly Func<FoundExtension, ExtensionState> _getState;

    private readonly HashSet<FoundExtension> _running;
    private readonly Dictionary<FoundExtension, List<FoundExtension>> _givers;
    private readonly Dictionary<FoundExtension, List<ExtensionLinkProblem>> _problems;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionLinkPlan"/> class.
    /// </summary>
    /// <param name="extensions">The extensions that were found.</param>
    /// <param name="getState">Tells whether an extension is turned on.</param>
    public ExtensionLinkPlan(IReadOnlyList<FoundExtension> extensions, Func<FoundExtension, ExtensionState> getState)
    {
        _extensions = extensions;
        _getState = getState;
        _givers = extensions.ToDictionary(static extension => extension, static _ => new List<FoundExtension>());
        _problems = extensions.ToDictionary(static extension => extension, static _ => new List<ExtensionLinkProblem>());

        foreach (FoundExtension user in extensions)
            AddNeededGivers(user);

        _running = [.. extensions.Where(extension => extension.Problem is null && getState(extension) is ExtensionState.TurnedOn && _problems[extension].Count == 0)];

        RemoveThoseWithoutGivers();
        RefuseCircles();
        RemoveThoseWithoutGivers();
        ReportGiversThatCannotStart();
        AddOptionalGivers();
    }

    /// <summary>
    /// Gets the givers that an extension gets.
    /// </summary>
    /// <param name="user">The extension.</param>
    /// <returns>The givers, which form no circle for an extension that runs.</returns>
    public IReadOnlyList<FoundExtension> GetGivers(FoundExtension user)
        => _givers[user];

    /// <summary>
    /// Gets why an extension does not get some of its givers.
    /// </summary>
    /// <param name="user">The extension.</param>
    /// <returns>The problems.</returns>
    public IReadOnlyList<ExtensionLinkProblem> GetProblems(FoundExtension user)
        => _problems[user];

    private void AddNeededGivers(FoundExtension user)
    {
        foreach (ExtensionUse use in GetUses(user).Where(static use => !use.IsOptional))
        {
            if (FindProblem(use, out FoundExtension? giver) is { } problem)
                _problems[user].Add(problem);
            else if (giver is not null && FindSameLibrary(user, giver) is { } other)
                _problems[user].Add(new(ExtensionLinkProblemKind.SameLibrary, use, [giver, other]));
            else if (giver is not null)
                _givers[user].Add(giver);
        }
    }

    private void RemoveThoseWithoutGivers()
    {
        while (_running.RemoveWhere(user => !_givers[user].TrueForAll(_running.Contains)) > 0)
        { }
    }

    private void RefuseCircles()
    {
        foreach (FoundExtension user in _running)
        {
            if (FindWay(user, user) is not { } circle)
                continue;

            FoundExtension next = circle.ElementAtOrDefault(1) ?? user;

            _problems[user].Add(new(ExtensionLinkProblemKind.Circle, GetUses(user).First(use => Find(use.Id) == next), circle));
        }

        _running.RemoveWhere(user => _problems[user].Count > 0);
    }

    private void ReportGiversThatCannotStart()
    {
        foreach (FoundExtension user in _extensions.Where(user => !_problems[user].Exists(static problem => problem.Kind is ExtensionLinkProblemKind.Circle)))
        {
            foreach (FoundExtension giver in _givers[user].Where(giver => !_running.Contains(giver)))
                _problems[user].Add(new(ExtensionLinkProblemKind.CannotStart, GetUses(user).First(use => Find(use.Id) == giver), [giver]));

            _givers[user].RemoveAll(giver => !_running.Contains(giver));
        }
    }

    private void AddOptionalGivers()
    {
        var links = _extensions
            .SelectMany(static user => GetUses(user).Where(static use => use.IsOptional).Select(use => (User: user, Use: use)))
            .OrderBy(static link => link.User.Manifest?.Id, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static link => link.Use.Id, StringComparer.OrdinalIgnoreCase);

        foreach ((FoundExtension user, ExtensionUse use) in links)
        {
            if (FindProblem(use, out FoundExtension? giver) is { } problem)
                _problems[user].Add(problem);
            else if (giver is null)
                continue;
            else if (!_running.Contains(giver))
                _problems[user].Add(new(ExtensionLinkProblemKind.CannotStart, use, [giver]));
            else if (giver != user && FindSameLibrary(user, giver) is { } other)
                _problems[user].Add(new(ExtensionLinkProblemKind.SameLibrary, use, [giver, other]));
            else if (giver == user || FindWay(giver, user) is not null)
                _problems[user].Add(new(ExtensionLinkProblemKind.StartsLater, use, [giver]));
            else
                _givers[user].Add(giver);
        }
    }

    // What is wrong with the giver itself, apart from those that it uses. What the user cannot solve by turning it on comes first.
    private ExtensionLinkProblem? FindProblem(ExtensionUse use, out FoundExtension? giver)
    {
        giver = Find(use.Id);

        if (giver is null)
            return new(ExtensionLinkProblemKind.Missing, use, []);

        VersionFit fit = Version.TryParse(giver.Manifest?.Version, out Version? version) ? ExtensionCompatibility.Compare(use.Version, version) : VersionFit.TooOld;

        ExtensionLinkProblemKind? kind = (giver.Problem, fit, _getState(giver)) switch
        {
            (not null, _, _) => ExtensionLinkProblemKind.CannotStart,
            (_, VersionFit.TooOld, _) => ExtensionLinkProblemKind.TooOld,
            (_, VersionFit.TooNew, _) => ExtensionLinkProblemKind.TooNew,
            (_, _, ExtensionState.Failed) => ExtensionLinkProblemKind.Failed,
            (_, _, ExtensionState.TurnedOff) => ExtensionLinkProblemKind.TurnedOff,
            _ => null
        };

        return kind is { } found ? new(found, use, [giver]) : null;
    }

    // The user itself, or a giver that it has already, with a shared DLL of the same name. A DLL is found by its name, so the user can have only one of the two.
    private FoundExtension? FindSameLibrary(FoundExtension user, FoundExtension giver)
    {
        return giver.Manifest?.SharedFile is { } file
            ? _givers[user].Prepend(user).FirstOrDefault(other => other != giver && string.Equals(other.Manifest?.SharedFile, file, StringComparison.OrdinalIgnoreCase))
            : null;
    }

    // The extensions from the start to the last before the end, each with the next one as its giver, or null when no way leads there.
    private IReadOnlyList<FoundExtension>? FindWay(FoundExtension start, FoundExtension end)
    {
        var visited = new HashSet<FoundExtension>();

        return Follow(start);

        IReadOnlyList<FoundExtension>? Follow(FoundExtension extension)
        {
            foreach (FoundExtension giver in _givers[extension])
            {
                if (giver == end)
                    return [extension];

                if (visited.Add(giver) && Follow(giver) is { } rest)
                    return [extension, .. rest];
            }

            return null;
        }
    }

    private FoundExtension? Find(string id)
        => _extensions.FirstOrDefault(extension => string.Equals(extension.Manifest?.Id, id, StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<ExtensionUse> GetUses(FoundExtension extension)
        => extension.Manifest?.Uses ?? [];
}
