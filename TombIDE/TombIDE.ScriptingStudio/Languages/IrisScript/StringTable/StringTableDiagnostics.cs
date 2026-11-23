using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Features.Problems;

namespace TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;

/// <summary>
/// A diagnostic of the text of a language file, at a line of it.
/// </summary>
/// <param name="Line">The zero-based line.</param>
/// <param name="Severity">The severity.</param>
/// <param name="Message">The message.</param>
internal sealed record StringTableDiagnostic(int Line, DiagnosticSeverity Severity, string Message);

/// <summary>
/// Tells the string table which lines of its document have a diagnostic, so the rows can be marked.
/// </summary>
internal interface IStringTableDiagnostics
{
	/// <summary>
	/// Occurs when the diagnostics of the document changed.
	/// </summary>
	event EventHandler? Changed;

	/// <summary>
	/// Reads the diagnostics of the document now.
	/// </summary>
	/// <returns>The diagnostics, with a line each.</returns>
	IReadOnlyList<StringTableDiagnostic> Read();
}

/// <summary>
/// The diagnostics of one document as the Problems list holds them.
/// </summary>
internal sealed class ProblemsStringTableDiagnostics : IStringTableDiagnostics, IDisposable
{
	private readonly ProblemsService _problems;
	private readonly DocumentUri _document;
	private readonly IEqualityComparer<DocumentUri> _identity;

	/// <summary>
	/// Initializes a new instance of the <see cref="ProblemsStringTableDiagnostics"/> class.
	/// </summary>
	/// <param name="problems">The problems service.</param>
	/// <param name="document">The document.</param>
	/// <param name="identity">How two document URIs are told to be the same file.</param>
	public ProblemsStringTableDiagnostics(ProblemsService problems, DocumentUri document, IEqualityComparer<DocumentUri> identity)
	{
		_problems = problems;
		_document = document;
		_identity = identity;

		_problems.Tracker.Changed += HandleChanged;
	}

	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <inheritdoc/>
	public IReadOnlyList<StringTableDiagnostic> Read()
		=> [.. Flatten(_problems.Tracker.Groups)
			.Where(entry => _identity.Equals(entry.DocumentUri, _document))
			.Select(static entry => new StringTableDiagnostic(entry.Range.Start.Line, entry.Severity, entry.Message))];

	/// <inheritdoc/>
	public void Dispose()
		=> _problems.Tracker.Changed -= HandleChanged;

	private static IEnumerable<ProblemEntry> Flatten(IEnumerable<ProblemGroup> groups)
	{
		foreach (ProblemGroup group in groups)
		{
			foreach (ProblemEntry entry in group.Entries)
				yield return entry;

			foreach (ProblemEntry entry in Flatten(group.Children))
				yield return entry;
		}
	}

	private void HandleChanged(object? sender, EventArgs e)
		=> Changed?.Invoke(this, EventArgs.Empty);
}
