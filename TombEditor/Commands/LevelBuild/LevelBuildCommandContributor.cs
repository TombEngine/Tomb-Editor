#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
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
/// run, which <c>edit.undo-own</c> takes back; Build level of the menu fills it in without an undo step.
/// </remarks>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class LevelBuildCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILevelBuildServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None.Including([.. InteractiveCommandIds]), editor, states, text, getWindowOwner)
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
        yield return CancellableCore<CompileLevelArguments, CompileLevelResult>(LevelBuildCommandIds.Compile, "LevelBuild.Compile", services.Compile);
        yield return CancellableCore<PlayLevelArguments, PlayLevelResult>(LevelBuildCommandIds.Play, "LevelBuild.Play", services.Play);
        yield return Query<CompileLogArguments, CompileLogResult>(LevelBuildCommandIds.CompileLog, "LevelBuild.CompileLog", services.ReadLog);
        yield return Query<LevelCheckArguments, LevelCheckResult>(LevelBuildCommandIds.Check, "LevelBuild.Check", services.Check);
    }
}
