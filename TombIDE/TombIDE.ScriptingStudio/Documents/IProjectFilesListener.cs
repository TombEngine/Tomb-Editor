using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// A part of the studio that reads project files and has to know when they change on disk outside the editor (a file created, deleted or
/// edited by another program, a checkout, a build).
/// </summary>
/// <remarks>
/// Register it as a scoped service; the reload service calls it on the UI thread after the changes of the script folder were collected.
/// <c>.tide</c> is never reported. The call returns at once: a listener that reads files does so on another thread.
/// </remarks>
internal interface IProjectFilesListener
{
	/// <summary>
	/// Reports that files changed on disk.
	/// </summary>
	/// <param name="paths">The full paths of the files that were created, changed or deleted.</param>
	void OnFilesChanged(IReadOnlyList<string> paths);
}
