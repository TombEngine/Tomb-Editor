using Microsoft.Extensions.DependencyInjection;
using TombEditor.Commands;
using TombEditor.Composition;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// The interactive ids that the command groups of the editor claim, read from the container of the editor: the cases of the second characterization driver, which runs the covered
/// commands of the groups through the host.
/// </summary>
internal static class RegisteredGroups
{
    /// <summary>Gets the names of the interactive commands that a registered group declares.</summary>
    public static IReadOnlySet<string> ClaimedIds { get; } = Read();

    private static HashSet<string> Read()
        => StaWorker.Run(
            "The ids that the command groups claim",
            static () =>
            {
                var services = new ServiceCollection();

                services.AddTombEditor(static () => null);

                using var provider = services.BuildServiceProvider();

                return provider.GetServices<ICommandGroup>().SelectMany(static group => group.ClaimedIds).ToHashSet(StringComparer.Ordinal);
            });
}
