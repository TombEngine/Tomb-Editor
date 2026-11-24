using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// Connects the find widget of every editor view to the studio (plan owner feedback 3): the host that answers for the blocks and for the scopes past the document, the texts and the
/// width that the user keeps, and the seeding of the query from the word at the caret.
/// </summary>
internal sealed class FindWidgetHosting(DocumentSession documents, FindScopeService scopes, FindWidgetState state) : IStudioStartupStep, IDisposable
{
	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		state.Load();

		documents.ViewOpened += HandleViewOpened;
		documents.ViewClosing += HandleViewClosing;

		foreach (ScriptEditorView view in documents.Views.ToList())
			Connect(view);

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		documents.ViewOpened -= HandleViewOpened;
		documents.ViewClosing -= HandleViewClosing;
	}

	private void HandleViewOpened(object? sender, DocumentViewEventArgs e)
		=> Connect(e.View);

	private void HandleViewClosing(object? sender, DocumentViewEventArgs e)
		=> state.Detach(e.View.FindBar);

	private void Connect(ScriptEditorView view)
	{
		view.FindBar.SeedsFromWordAtCaret = true;
		view.FindBar.Host = new StudioFindHost(view, scopes);

		state.Attach(view.FindBar);
	}
}
