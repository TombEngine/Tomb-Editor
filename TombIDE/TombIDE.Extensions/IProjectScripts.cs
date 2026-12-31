using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// The script files of the open projects, with what the user has typed in them. An extension can count the words of the texts, look for names that are never used, or show the place in a file that a line of
/// its report is about. It can be used on any thread.
/// Only TombIDE implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// A script file is a file inside of <see cref="GameProject.ScriptFolder"/> that the script editor has a language for. Hidden files and folders are left out, and so is what belongs to the engine alone. A
/// name of a file is its full path, or a path that starts at the script folder.
/// </para>
/// <para>
/// The events are raised on the UI thread in a turn after the change (<see cref="TombLib.Extensions.IProgram"/> says how handlers work), so the new state can be read by then; several changes of a file that
/// come together are told as one. They begin when the script editor of a project has started, shortly after the project was opened. A call that needs the script editor waits for it.
/// </para>
/// </remarks>
public interface IProjectScripts
{
	/// <summary>Raised when the text of a script file is different, or the file is new or gone: the user types in it, an extension edits it, or another program writes it.</summary>
	event Func<ScriptFileNotice, Task> Changed;

	/// <summary>Raised when TombIDE saved a script file: the user or the autosave did, or an edit of an extension, also when no tab shows the file.</summary>
	event Func<ScriptFileNotice, Task> Saved;

	/// <summary>Raised when a file was opened in a tab, or a tab was closed.</summary>
	event Func<ScriptEditorNotice, Task> OpenFilesChanged;

	/// <summary>Raised when the user went to another file, or moved the caret or selected something else in it.</summary>
	event Func<ScriptEditorNotice, Task> ActiveChanged;

	/// <summary>
	/// Lists the script files of a project.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the search.</param>
	/// <returns>The files in the order of their paths, or <see langword="null"/> when the project is not open.</returns>
	Task<IReadOnlyList<ScriptFile>?> GetFilesAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads the text of a script file, with what the user has typed and not saved.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="fileName">The file.</param>
	/// <param name="cancellationToken">Cancels the reading.</param>
	/// <returns>The text, or <see langword="null"/> when the project is not open, or has no such script file.</returns>
	/// <exception cref="System.IO.IOException">The file cannot be read, for example because another program has it in use, or its text is longer than TombIDE takes.</exception>
	Task<ScriptText?> ReadAsync(ProjectId project, string fileName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Gets the script file that the user works in, or worked in last while another page of the project is in front.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The file with the selection, the caret and the visible lines, or <see langword="null"/> when no script file is open.</returns>
	ActiveScript? GetActive(ProjectId project);

	/// <summary>
	/// Shows a script file to the user: the project comes to the front with its script editor.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="fileName">The file.</param>
	/// <param name="range">What is selected in it, or <see langword="null"/> to leave the caret where it was. A place that the text does not have becomes the nearest one.</param>
	/// <param name="cancellationToken">Cancels the wait for the script editor.</param>
	/// <returns>The outcome. It is refused while a window is open that has to be closed first, or while a page works that the user cannot leave.</returns>
	/// <remarks>Use it for what the user asked to see, because it takes the user away from the present place.</remarks>
	Task<ProjectOutcome> ShowAsync(ProjectId project, string fileName, TextRange? range = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// Shows a line of a script file as <see cref="ShowAsync"/> does, but leaves the caret and the selection of the file where they are, so the user goes on typing at the former place.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="fileName">The file.</param>
	/// <param name="line">The line, from 1 on. One behind the end of the text becomes the last one.</param>
	/// <param name="cancellationToken">Cancels the wait for the script editor.</param>
	/// <returns>The outcome.</returns>
	/// <remarks>A line that is folded away is unfolded. A file that is shown as a table of strings has no caret, so its row is selected.</remarks>
	Task<ProjectOutcome> ShowLineAsync(ProjectId project, string fileName, int line, CancellationToken cancellationToken = default);
}

/// <summary>
/// Tells that something happened to a script file.
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="FileName">The full path of the file.</param>
public sealed record ScriptFileNotice(ProjectId Project, string FileName)
{
	/// <summary>Gets a value indicating whether edits of the extension that hears this made all of the change.</summary>
	public bool IsOwn { get; init; }
}

/// <summary>
/// Tells that the script editor of a project shows something else.
/// </summary>
/// <param name="Project">The project.</param>
public sealed record ScriptEditorNotice(ProjectId Project);
