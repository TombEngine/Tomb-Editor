using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// Changes the list of levels of the open projects as the Level Manager of TombIDE does. An extension can make levels from its own templates, or name and order many levels by a rule. It can be used on any
/// thread.
/// Only TombIDE implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// A level is named by its folder (<see cref="ProjectLevel.Folder"/>), which changes when a rename takes the folder along. The changes are written at once and have no undo. A change that is not possible is
/// refused before anything is written. When one fails later, everything is as it was, or <see cref="Outcome.Reason"/> says what is left.
/// </para>
/// <para>
/// A project changes one thing at a time, so a change is refused while its levels are being built, while the user or another extension changes it, and while a window is open over the main window.
/// </para>
/// </remarks>
public interface IProjectLevels
{
	/// <summary>
	/// Makes a level from the template of the engine: a folder in <see cref="GameProject.LevelsFolder"/> with a <c>.prj2</c> file. The extension can change the file afterwards.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">What the level is like.</param>
	/// <param name="cancellationToken">Cancels the work. What was made by then is removed.</param>
	/// <returns>The outcome, with the new level at the end of the list.</returns>
	Task<LevelOutcome> CreateAsync(ProjectId project, NewLevel level, CancellationToken cancellationToken = default);

	/// <summary>
	/// Adds a level that was made elsewhere. Its files are copied into a new folder in <see cref="GameProject.LevelsFolder"/>, or stay where they are.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The level and its files.</param>
	/// <param name="cancellationToken">Cancels the work. What was copied by then is removed.</param>
	/// <returns>The outcome, with the new level at the end of the list. <see cref="LevelOutcome.Warnings"/> names the files that did not get the settings of the project.</returns>
	Task<LevelOutcome> ImportAsync(ProjectId project, LevelImport level, CancellationToken cancellationToken = default);

	/// <summary>
	/// Renames a level. Its <c>.prj2</c> files and the built level keep their names.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="folder">The folder of the level.</param>
	/// <param name="rename">The new name, and what goes with it.</param>
	/// <param name="cancellationToken">Cancels the work before it is done.</param>
	/// <returns>The outcome, with the level as it is now.</returns>
	Task<LevelOutcome> RenameAsync(ProjectId project, string folder, LevelRename rename, CancellationToken cancellationToken = default);

	/// <summary>
	/// Moves a level to another place in the list.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="folder">The folder of the level.</param>
	/// <param name="index">The new place, from 0. The other levels keep their order.</param>
	/// <param name="cancellationToken">Cancels the work before it is done.</param>
	/// <returns>The outcome. A place after the last level is refused.</returns>
	Task<LevelOutcome> MoveAsync(ProjectId project, string folder, int index, CancellationToken cancellationToken = default);

	/// <summary>
	/// Chooses the <c>.prj2</c> file that TombIDE opens and builds for a level.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="folder">The folder of the level.</param>
	/// <param name="fileName">The name or the full path of a file in the folder, or <see langword="null"/> for the one that was saved last.</param>
	/// <param name="cancellationToken">Cancels the work before it is done.</param>
	/// <returns>The outcome, with the level as it is now.</returns>
	Task<LevelOutcome> ChooseFileAsync(ProjectId project, string folder, string? fileName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Deletes a level after TombIDE has asked the user, each time and with the same question as in the Level Manager. The folder goes into the recycle bin. A level outside of
	/// <see cref="GameProject.LevelsFolder"/> only leaves the list, and its files stay. So does one whose folder is a link, is in one, or has another level of the list in it, which <see cref="LevelOutcome.Warnings"/> says.
	/// Such a level comes back to the list when the user refreshes it or opens the project again, as long as its folder is right in the levels folder.
	/// What the scripts have about the level stays too.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="folder">The folder of the level.</param>
	/// <param name="cancellationToken">Cancels the work. Once TombIDE asks the user, the answer counts.</param>
	/// <returns>The outcome, with the level as it was; it is refused with <see cref="RefusalKind.Declined"/> when the user did not agree.</returns>
	Task<LevelOutcome> DeleteAsync(ProjectId project, string folder, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads whether the scripts of a project know a level, with what is typed there and not saved yet.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="levelName">The name of the level. The project does not need to have the level any more.</param>
	/// <param name="cancellationToken">Cancels the reading.</param>
	/// <returns>What the scripts have, or <see langword="null"/> when the project is not open or its scripts cannot be read.</returns>
	Task<LevelScriptState?> ReadScriptEntryAsync(ProjectId project, string levelName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Adds a level to the scripts, with its entry and its name in the texts of the game. It can be done while levels are being built.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="folder">The folder of the level.</param>
	/// <param name="entry">What the scripts get.</param>
	/// <param name="cancellationToken">Cancels the work before it is done.</param>
	/// <returns>
	/// The outcome; it is <see cref="OutcomeKind.Unchanged"/> when the scripts have the level already, and refused when they have a part of it. <see cref="LevelOutcome.Warnings"/> says when the scripts took only a part.
	/// </returns>
	Task<LevelOutcome> AddScriptEntryAsync(ProjectId project, string folder, LevelScriptEntry entry, CancellationToken cancellationToken = default);

	/// <summary>
	/// Removes a level from the scripts. Only what surely belongs to the level goes; <see cref="LevelOutcome.Warnings"/> says when something is left. It can be done while levels are being built.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="levelName">The name of the level. The project does not need to have the level any more.</param>
	/// <param name="cancellationToken">Cancels the work before it is done.</param>
	/// <returns>The outcome; it is <see cref="OutcomeKind.Unchanged"/> when the scripts do not know the level.</returns>
	Task<LevelOutcome> RemoveScriptEntryAsync(ProjectId project, string levelName, CancellationToken cancellationToken = default);
}

/// <summary>
/// What became of a change of the levels of a project.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record LevelOutcome(OutcomeKind Kind) : Outcome(Kind)
{
	/// <summary>Gets the level that it is about, or <see langword="null"/> when there is none.</summary>
	public ProjectLevel? Level { get; init; }

	/// <summary>Gets what the user should know although the change was made, in the language of the user, such as that the scripts could not follow.</summary>
	public IReadOnlyList<string> Warnings { get; init; } = [];

	/// <summary>
	/// Gets a value indicating whether <see cref="IProjectLevels.DeleteAsync"/> moved the folder of the level to the recycle bin, where the user can bring it back. Otherwise the folder is where it was, if there
	/// was one. It can be <see langword="true"/> for a refused delete too, when the level could not leave the list afterwards.
	/// </summary>
	public bool IsRecycled { get; init; }

	/// <summary>
	/// Gets what became of the scripts, or <see langword="null"/> when they had nothing to do with the change, such as a rename that leaves them alone. A level can be made, imported or renamed without them;
	/// <see cref="Warnings"/> says so too.
	/// </summary>
	[Experimental(ExperimentalTypes.Projects)]
	public LevelScriptOutcome? Scripts { get; init; }
}

/// <summary>
/// What became of the script entry of a level.
/// </summary>
/// <param name="IsChanged">Whether the scripts were changed.</param>
[Experimental(ExperimentalTypes.Projects)]
public sealed record LevelScriptOutcome(bool IsChanged)
{
	/// <summary>Gets the script that has the entries of the levels.</summary>
	public LevelScriptKind Kind { get; init; }

	/// <summary>
	/// Gets why the scripts were not changed, in the language of the user. When they were, it tells what is not as it should be: they have only a part of what the engine needs about a new level, or something of a
	/// removed level is left. It is <see langword="null"/> when all is well.
	/// </summary>
	public string? Reason { get; init; }
}

/// <summary>
/// A level that TombIDE makes.
/// </summary>
/// <param name="Name">The name. Characters that a folder or a script cannot have are left out, and it must be of plain English characters.</param>
public sealed record NewLevel(string Name)
{
	/// <summary>Gets the name of the <c>.prj2</c> file and of the level file for the game, without an extension. <see langword="null"/> takes it from the name of the level.</summary>
	public string? DataFileName { get; init; }

	/// <summary>Gets what the scripts get about the level, or <see langword="null"/> to leave them as they are.</summary>
	public LevelScriptEntry? ScriptEntry { get; init; }
}

/// <summary>
/// A level that was made elsewhere.
/// </summary>
/// <param name="FileName">The full path of the <c>.prj2</c> file that TombIDE will open and build.</param>
public sealed record LevelImport(string FileName)
{
	/// <summary>Gets the name of the level, or <see langword="null"/> for the name of the file. The rules are those of <see cref="NewLevel.Name"/>.</summary>
	public string? Name { get; init; }

	/// <summary>Gets the name of the level file for the game, without an extension. <see langword="null"/> takes it from the name of the level.</summary>
	public string? DataFileName { get; init; }

	/// <summary>Gets the full paths of more <c>.prj2</c> files of the same folder that are copied too.</summary>
	public IReadOnlyList<string> MoreFiles { get; init; } = [];

	/// <summary>
	/// Gets a value indicating whether the files stay where they are, and the level is outside of <see cref="GameProject.LevelsFolder"/>. Otherwise they are copied, and the copies get the game settings of the project.
	/// </summary>
	public bool StaysInPlace { get; init; }

	/// <summary>
	/// Gets a value indicating whether the <c>.prj2</c> files of a level that stays in place get the game settings of the project too, so that they are built into its engine folder. This writes the files, and it is
	/// refused while Tomb Editor has one of them open. The files are written before the level is in the list: when the import fails or is canceled after that, the reason names them.
	/// </summary>
	public bool ChangesFilesInPlace { get; init; }

	/// <summary>Gets what the scripts get about the level, or <see langword="null"/> to leave them as they are.</summary>
	public LevelScriptEntry? ScriptEntry { get; init; }
}

/// <summary>
/// What the scripts get about a level.
/// </summary>
public sealed record LevelScriptEntry
{
	/// <summary>
	/// Gets the name of the level file for the game, without an extension. <see langword="null"/> takes it from the name of the level. A level that is made or imported has the name already, and this one is not used.
	/// </summary>
	public string? DataFileName { get; init; }

	/// <summary>Gets the number of the ambient sound or track, or <see langword="null"/> for the usual one of the engine.</summary>
	public int? AmbientSound { get; init; }

	/// <summary>Gets a value indicating whether the level has a horizon. An engine without this setting does not use it.</summary>
	public bool HasHorizon { get; init; }
}

/// <summary>
/// A new name for a level.
/// </summary>
/// <param name="Name">The name. Characters that a folder or a script cannot have are left out.</param>
public sealed record LevelRename(string Name)
{
	/// <summary>
	/// Gets a value indicating whether the folder keeps its name. Otherwise it is renamed too, which is refused while Tomb Editor has a file of it open or another level of the list is in it. The folder of a level outside of
	/// <see cref="GameProject.LevelsFolder"/> always keeps its name.
	/// </summary>
	public bool KeepsFolder { get; init; }

	/// <summary>Gets a value indicating whether the scripts keep the old name. Otherwise they are changed too, when they have all that the engine needs about the level.</summary>
	public bool KeepsScriptEntry { get; init; }
}

/// <summary>
/// What the scripts have about a level.
/// </summary>
/// <param name="HasEntry">Whether the main script has an entry for the level.</param>
/// <param name="HasName">Whether the texts of the game have the name of the level.</param>
public sealed record LevelScriptState(bool HasEntry, bool HasName)
{
	/// <summary>Gets the script that has the entries of the levels.</summary>
	[Experimental(ExperimentalTypes.Projects)]
	public LevelScriptKind Kind { get; init; }

	/// <summary>
	/// Gets why TombIDE cannot give the level a new name in the scripts, in the language of the user, or <see langword="null"/> when it can. A file that cannot be written is found only by the change itself.
	/// </summary>
	[Experimental(ExperimentalTypes.Projects)]
	public string? RenameObstacle { get; init; }

	/// <summary>Gets why TombIDE cannot remove the level from the scripts, in the language of the user, or <see langword="null"/> when it can remove at least a part of it.</summary>
	[Experimental(ExperimentalTypes.Projects)]
	public string? RemovalObstacle { get; init; }
}

/// <summary>
/// The script that has the entries of the levels, which depends on the engine.
/// </summary>
[Experimental(ExperimentalTypes.Projects)]
public enum LevelScriptKind
{
	/// <summary>A text script with a section for each level, as the classic engines have it.</summary>
	Classic,

	/// <summary>A Lua script that adds the levels.</summary>
	Lua,

	/// <summary>A game flow file in the JSON format.</summary>
	GameFlow
}
