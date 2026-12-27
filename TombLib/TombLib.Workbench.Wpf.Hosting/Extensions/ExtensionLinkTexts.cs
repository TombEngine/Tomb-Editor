using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Says in the language of the user how extensions depend on each other.
/// </summary>
/// <param name="text">The language service.</param>
/// <param name="program">The name of the program.</param>
internal sealed class ExtensionLinkTexts(ILocalizationService text, string program)
{
    private const string Section = "~TombLib.Extensions.";

    /// <summary>
    /// Says why an extension cannot use other ones.
    /// </summary>
    /// <param name="problems">The reasons.</param>
    /// <returns>One line for each, or an empty text without any.</returns>
    public string Describe(IEnumerable<ExtensionLinkProblem> problems)
        => string.Join('\n', problems.Select(Describe));

    /// <summary>
    /// Says which extensions do not start without another one.
    /// </summary>
    /// <param name="giver">The other one.</param>
    /// <param name="users">The extensions that need it.</param>
    /// <returns>The text, or an empty one when there are none.</returns>
    public string DescribeUsers(FoundExtension giver, IReadOnlyList<FoundExtension> users)
        => users.Count > 0 ? text.Format(Section + "NeededBy", giver.Name, JoinNames(users)) : string.Empty;

    private string Describe(ExtensionLinkProblem problem)
    {
        if (problem.Kind is ExtensionLinkProblemKind.Circle)
            return text.Format(Section + "NeedEachOther", JoinNames(problem.Extensions));

        FoundExtension? giver = problem.Extensions.FirstOrDefault();
        string name = giver?.Name ?? problem.Use.Id;

        string reason = problem.Kind switch
        {
            ExtensionLinkProblemKind.Missing => text.Format(Section + "GiverMissing", name, program),
            ExtensionLinkProblemKind.TurnedOff => text.Format(Section + "GiverTurnedOff", name),
            ExtensionLinkProblemKind.TooOld => text.Format(Section + "GiverTooOld", giver?.Manifest?.Version ?? string.Empty),
            ExtensionLinkProblemKind.TooNew => text.Format(Section + "GiverTooNew", giver?.Manifest?.Version ?? string.Empty),
            ExtensionLinkProblemKind.Failed => text.Format(Section + "GiverFailed", name),
            ExtensionLinkProblemKind.SameLibrary => text.Format(Section + "GiverSameLibrary", name, problem.Extensions[^1].Name, giver?.Manifest?.SharedFile ?? string.Empty),
            ExtensionLinkProblemKind.StartsLater => text.Format(Section + "GiverStartsLater", name),
            _ => text.Format(Section + "GiverCannotStart", name)
        };

        return text.Format(Section + (problem.KeepsFromStarting ? "Needs" : "CanUse"), name, problem.Use.Version, reason);
    }

    private static string JoinNames(IEnumerable<FoundExtension> extensions)
        => string.Join(", ", extensions.Select(static extension => extension.Name));
}
