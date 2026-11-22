using System.Collections.Generic;

namespace TombLib.Scripting.ClassicScript;

/// <summary>
/// What the application tells a ClassicScript binding about changes it cannot see through the document synchronization.
/// </summary>
/// <remarks>
/// The document synchronization target of the feature set of a binding (<c>LanguageFeatures.DocumentSynchronization</c> of
/// <see cref="ClassicScriptLanguage"/>) implements this interface, so a file watcher of the application reaches it with a cast.
/// </remarks>
public interface IClassicScriptProjectNotifications
{
	/// <summary>
	/// Reports that files changed on disk outside the editor (a file created, deleted or edited by another program, a checkout).
	/// </summary>
	/// <param name="paths">The full paths of the files that changed; nothing happens for an empty list.</param>
	/// <remarks>
	/// The binding reads the files of its project and its environment again on a pool thread, and computes the semantic tokens of the
	/// open documents again when the set of files or the environment is another. It returns at once and may be called from any thread.
	/// </remarks>
	// TODO(phase 5, "file watcher", T47f): FileReloadCoordinator / FileWatchSupervisor of the workbench calls NotifyFilesChanged on the
	// feature set of every ClassicScript binding when a file changes on disk and the document is not the one that changed.
	void NotifyFilesChanged(IEnumerable<string> paths);
}
