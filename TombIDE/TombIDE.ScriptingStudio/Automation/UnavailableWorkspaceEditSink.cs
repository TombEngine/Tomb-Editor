using Nickelony.CodeKit.LanguageFeatures.Editing;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Automation;

/// <summary>
/// The sink that is registered until the documents core exists: it refuses every edit.
/// </summary>
internal sealed class UnavailableWorkspaceEditSink : IWorkspaceEditSink
{
	/// <inheritdoc/>
	public Task ApplyAsync(WorkspaceEdit edit, string description, CancellationToken cancellationToken)
		=> Task.FromException(new NotSupportedException("The new Scripting Studio cannot change script files yet: its documents are not built."));
}
