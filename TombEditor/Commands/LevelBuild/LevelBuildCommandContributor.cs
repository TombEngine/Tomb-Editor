#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LevelBuild;

/// <summary>
/// The Level build command group: the Action <c>level.compile</c>, which compiles the level into its game level file without a window and answers its log as data, and the Queries
/// <c>level.compile-log</c> (a page of that log) and <c>level.check</c> (the findings of the level checks with room and sector) (<see cref="ILevelBuildServices"/>), and, under their
/// interactive ids (Interactive wrappers), Build level and the two build-and-play commands of the File menu, which open the build window and run the same checks and the same compile
/// (<see cref="LevelBuildServices"/>).
/// </summary>
/// <remarks>
/// <c>level.compile</c> writes the game files, which no undo takes back. What it fills in that the level did not have (the default sound catalog, the sounds) is one undo step of the
/// run, which <c>edit.undo-own</c> takes back, and Build level of the menu makes the same step.
/// </remarks>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class LevelBuildCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ILevelBuildServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None.Including([.. InteractiveCommandIds]), runner, states, text)
{
    /// <summary>Gets the interactive commands that the group claims: the three of the type File that build the level. The Level files group leaves them out of its claim.</summary>
    internal static IReadOnlyList<string> InteractiveCommandIds { get; } = ["BuildLevel", "BuildAndPlay", "BuildAndPlayPreview"];

    /// <inheritdoc />
    public override string Contributor => "level-build";

    /// <inheritdoc />
    protected override string CategoryKey => "LevelBuild.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return CancellableCore<CompileLevelArguments, CompileLevelResult>(LevelBuildCommandIds.Compile, "LevelBuild.Compile", (arguments, cancellationToken) => services.Value.Compile(arguments, cancellationToken));
        yield return CancellableCore<PlayLevelArguments, PlayLevelResult>(LevelBuildCommandIds.Play, "LevelBuild.Play", (arguments, cancellationToken) => services.Value.Play(arguments, cancellationToken));
        yield return Query<CompileLogArguments, CompileLogResult>(LevelBuildCommandIds.CompileLog, "LevelBuild.CompileLog", arguments => services.Value.ReadLog(arguments));
        yield return Query<LevelCheckArguments, LevelCheckResult>(LevelBuildCommandIds.Check, "LevelBuild.Check", arguments => services.Value.Check(arguments));
    }
}
