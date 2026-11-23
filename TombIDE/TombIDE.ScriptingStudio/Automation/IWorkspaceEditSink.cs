using Nickelony.CodeKit.LanguageFeatures.Editing;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Automation;

/// <summary>
/// Applies the edit of a request to the files of the project: open or closed, as one undo step.
/// </summary>
/// <remarks>
/// The documents core of phase 5 implements it over the <c>WorkspaceEditApplier</c> (with the finishing rules of the silent actions, phase 9).
/// Until then the registered sink refuses every edit, so a request fails visibly instead of being lost.
/// </remarks>
public interface IWorkspaceEditSink
{
	/// <summary>
	/// Applies an edit.
	/// </summary>
	/// <param name="edit">The edit; it can touch several files and create or rename files.</param>
	/// <param name="description">The text of the undo step.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>A task that completes when the edit is applied.</returns>
	Task ApplyAsync(WorkspaceEdit edit, string description, CancellationToken cancellationToken);
}
