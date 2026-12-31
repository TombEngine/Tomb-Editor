using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// The projects that are open in TombIDE, with their levels. An extension can list them for a report or a check, follow them, and open and close them for work on many projects. It can be used on any
/// thread.
/// Only TombIDE implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// Everything that it gives is a copy that does not follow later changes. The events are raised on the UI thread in a turn after the change (<see cref="TombLib.Extensions.IProgram"/> says how handlers work), so <see cref="GetAll"/> has the new state by then; several
/// changes that come together can be told as one.
/// </para>
/// <para>
/// A project that TombIDE opens with its start can come shortly after <see cref="TombLib.Extensions.IProgram.Ready"/>. An extension changes a project only through
/// the commands of the program (<see cref="TombLib.Extensions.IProgramCommands"/>), which TombIDE cannot undo; what it changes in the files of the project is its own affair.
/// </para>
/// </remarks>
public interface IOpenProjects
{
	/// <summary>Raised when a project was opened. TombIDE can still be making its missing files then; <see cref="OpenAsync"/> waits for them.</summary>
	event Func<ProjectNotice, Task> Opened;

	/// <summary>Raised with the new state when an open project changed: its name, one of its folders, or its list of levels. The files of the project are not watched.</summary>
	event Func<ProjectNotice, Task> Changed;

	/// <summary>Raised with the last state when a project was closed.</summary>
	event Func<ProjectNotice, Task> Closed;

	/// <summary>Raised when another project, or the start page, came to the front.</summary>
	event Func<FrontProjectNotice, Task> FrontChanged;

	/// <summary>Gets the project that is in front, or <see langword="null"/> while the start page is. Ask each time, because the user can go to another project.</summary>
	GameProject? Front { get; }

	/// <summary>
	/// Gets the open projects.
	/// </summary>
	/// <returns>The projects, in the order in which they were opened.</returns>
	IReadOnlyList<GameProject> GetAll();

	/// <summary>
	/// Reads the levels of an open project and looks for their files.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the search.</param>
	/// <returns>The levels in the order of the list in TombIDE, or <see langword="null"/> when the project is not open.</returns>
	Task<IReadOnlyList<ProjectLevel>?> GetLevelsAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Opens a project as the user does and waits until TombIDE has made its missing files. It comes to the front, and the other projects stay open.
	/// </summary>
	/// <param name="fileName">The full path of the <c>.trproj</c> file. A project of an earlier version of TombIDE is converted, as when the user opens it.</param>
	/// <param name="cancellationToken">Cancels the work. A project that is in the list by then stays open.</param>
	/// <returns>
	/// The outcome, with the project; it is <see cref="OutcomeKind.Unchanged"/> when the project was open already and only came to the front.
	/// </returns>
	/// <exception cref="ArgumentException"><paramref name="fileName"/> is not a full path.</exception>
	Task<ProjectOutcome> OpenAsync(string fileName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Closes a project as the user does. When something in it is not saved, TombIDE asks the user, who can keep the project open; the outcome is then <see cref="OutcomeKind.Refused"/>.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the wait for a project that is still being opened. Once TombIDE asks the user, the answer counts.</param>
	/// <returns>The outcome; it is <see cref="OutcomeKind.Unchanged"/> when the project is not open.</returns>
	/// <remarks>A project whose levels are being built, or that TombIDE works on in another way, is not closed.</remarks>
	Task<ProjectOutcome> CloseAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Renames a project with its <c>.trproj</c> file, and its folder when the extension wants it. The project stays open and keeps its id.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="rename">The new name, and what goes with it.</param>
	/// <param name="cancellationToken">Cancels the work before the files are renamed.</param>
	/// <returns>The outcome, with the project as it is now; it is refused with <see cref="RefusalKind.Declined"/> when the user was asked about unsaved work and did not agree.</returns>
	/// <remarks>
	/// It is refused while the levels are being built. When the folder is renamed, the script editor starts again, so TombIDE asks the user first when something is not saved; and it is refused while the game runs
	/// or Tomb Editor has a level of the project open, also one outside of the project folder.
	/// </remarks>
	Task<ProjectOutcome> RenameAsync(ProjectId project, ProjectRename rename, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads the languages of an open project, looks for the program that starts the game and for the main script, and tells what is missing and what keeps the project from being changed. The version of the
	/// engine is in <see cref="GetEngineStatusAsync(ProjectId, CancellationToken)"/>. An extension can write a data sheet of the project, show how all open projects are, or look before it publishes one.
	/// A project that is being opened is waited for, because TombIDE makes some of the missing files then.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the search.</param>
	/// <returns>The details, or <see langword="null"/> when the project is not open.</returns>
	[Experimental(ExperimentalTypes.Projects)]
	Task<ProjectDetails?> GetDetailsAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads which version of the engine a project has, whether TombIDE has an update for it, what that would replace and what is in its way. Nothing is changed. The answer can be some seconds old, because
	/// TombIDE does not open the files of the version each time.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the wait.</param>
	/// <returns>The version, or <see langword="null"/> when the project is not open or it cannot be read.</returns>
	Task<ProjectEngineStatus?> GetEngineStatusAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads the version of the engine of a project, and does so anew when the extension needs to know how it is now, for example after it changed files of the engine or before it publishes the game.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="readsAgain">Whether everything is read after this call. The page and the status bar of TombIDE show the new state too.</param>
	/// <param name="cancellationToken">Cancels the wait.</param>
	/// <returns>The version, or <see langword="null"/> when the project is not open or it cannot be read. With <paramref name="readsAgain"/>, an older answer never takes the place of one that cannot be read.</returns>
	[Experimental(ExperimentalTypes.Projects)]
	Task<ProjectEngineStatus?> GetEngineStatusAsync(ProjectId project, bool readsAgain, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads the list of the start page, which has the open projects too.
	/// </summary>
	/// <param name="cancellationToken">Cancels the reading.</param>
	/// <returns>The projects, in the order of the list.</returns>
	Task<IReadOnlyList<RecentProject>> GetRecentAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// A new name for a project.
/// </summary>
/// <param name="Name">The name. The <c>.trproj</c> file gets it without the characters that a file cannot have.</param>
public sealed record ProjectRename(string Name)
{
	/// <summary>Gets a value indicating whether the folder of the project gets the name too, which changes the path of every file in it.</summary>
	public bool RenamesFolder { get; init; }
}

/// <summary>
/// Tells that something happened to a project.
/// </summary>
/// <param name="Project">The project.</param>
public sealed record ProjectNotice(GameProject Project);

/// <summary>
/// Tells what is in front now.
/// </summary>
/// <param name="Project">The project, or <see langword="null"/> for the start page.</param>
public sealed record FrontProjectNotice(GameProject? Project);
