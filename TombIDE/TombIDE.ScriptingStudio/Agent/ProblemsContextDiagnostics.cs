using Nickelony.CodeKit.Editor.Context;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Features.Problems;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// Gives the editor context of the agent the problems that the Problems list shows for each open document, so <c>editor.getContext</c> carries the diagnostics
/// (a document without any reads as clean, not as unknown).
/// </summary>
/// <remarks>
/// The tracker raises its change on the UI thread, where the service of the context lives, and <see cref="GetDiagnostics"/> runs there too.
/// </remarks>
internal sealed class ProblemsContextDiagnostics : IContextDiagnosticsSource, IDisposable
{
	private readonly ProblemsService _problems;

	/// <summary>
	/// Initializes a new instance of the <see cref="ProblemsContextDiagnostics"/> class.
	/// </summary>
	/// <param name="problems">The problems of the project.</param>
	public ProblemsContextDiagnostics(ProblemsService problems)
	{
		_problems = problems;

		_problems.Tracker.Changed += HandleChanged;
	}

	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <inheritdoc/>
	/// <remarks>
	/// The ranges are the ones of the list, which follows the edits of the document, so <paramref name="lines"/> is not needed to place them.
	/// </remarks>
	public IReadOnlyList<ContextDiagnostic> GetDiagnostics(DocumentUri documentUri, TextLineMap lines)
		=> [.. _problems.GetDistinctEntries(documentUri).Select(static entry => new ContextDiagnostic(entry.Severity, entry.Message, entry.Code, entry.Source, entry.Range))];

	/// <inheritdoc/>
	public void Dispose()
		=> _problems.Tracker.Changed -= HandleChanged;

	private void HandleChanged(object? sender, EventArgs e)
		=> Changed?.Invoke(this, EventArgs.Empty);
}
