using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.Text;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// What the find widget of one editor asks of the studio: the block around the caret from the language of the document, and the scopes that reach past the document
/// (plan owner feedback 3).
/// </summary>
/// <param name="view">The editor whose widget this host serves.</param>
/// <param name="scopes">The service that answers for the open documents and the project.</param>
internal sealed class StudioFindHost(ScriptEditorView view, FindScopeService scopes) : IFindHost
{
	/// <inheritdoc/>
	public bool Supports(FindScopeKind kind)
		=> FindScopeService.Supports(kind);

	/// <inheritdoc/>
	public FindBlock? GetBlock(int offset)
		=> view.GetBlockAt(offset);

	/// <inheritdoc/>
	public Task<bool> TryContinueInOtherDocumentAsync(FindScopeKind kind, FindBarState state, bool forward, CancellationToken cancellationToken)
		=> scopes.TryContinueInOtherDocumentAsync(view, kind, state, forward, cancellationToken);

	/// <inheritdoc/>
	public Task FindAllAsync(FindScopeKind kind, FindBarState state, TextRange? range, CancellationToken cancellationToken)
		=> scopes.FindAllAsync(view, kind, state, range, cancellationToken);

	/// <inheritdoc/>
	public Task<int> ReplaceAllAsync(FindScopeKind kind, FindBarState state, CancellationToken cancellationToken)
		=> scopes.ReplaceAllAsync(view, kind, state, cancellationToken);
}
