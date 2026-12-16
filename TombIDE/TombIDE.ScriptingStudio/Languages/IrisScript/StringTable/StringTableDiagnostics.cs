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

	/// <summary>
	/// Initializes a new instance of the <see cref="ProblemsStringTableDiagnostics"/> class.
	/// </summary>
	/// <param name="problems">The problems service.</param>
	/// <param name="document">The document.</param>
	public ProblemsStringTableDiagnostics(ProblemsService problems, DocumentUri document)
	{
		_problems = problems;
		_document = document;

		_problems.Tracker.Changed += HandleChanged;
	}

	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <inheritdoc/>
	public IReadOnlyList<StringTableDiagnostic> Read()
		=> [.. _problems.Tracker.GetEntries(_document)
			.Select(static entry => new StringTableDiagnostic(entry.Range.Start.Line, entry.Severity, entry.Message))];

	/// <inheritdoc/>
	public void Dispose()
		=> _problems.Tracker.Changed -= HandleChanged;

	private void HandleChanged(object? sender, EventArgs e)
		=> Changed?.Invoke(this, EventArgs.Empty);
}
