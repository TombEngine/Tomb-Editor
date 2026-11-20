#nullable enable

using Nickelony.Toolkit.LocalPaths;

namespace TombIDE.ScriptingStudio.Workspace;

/// <summary>
/// Host-side contract for editor projections: exposes the document URI a view is bound to,
/// which the controller uses to map editors to tracked workspace documents.
/// </summary>
internal interface IWorkspaceScriptView
{
	/// <summary>Gets the URI of the document the view is currently bound to, or <see langword="null"/> when it is bound to none.</summary>
	DocumentUri? DocumentUri { get; }
}
