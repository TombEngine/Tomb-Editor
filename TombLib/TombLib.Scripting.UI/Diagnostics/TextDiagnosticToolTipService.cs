using ICSharpCode.AvalonEdit.Document;
using Nickelony.IDEKit.AvalonEdit.Text;
using Nickelony.IDEKit.Core.Diagnostics;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Diagnostics;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace TombLib.Scripting.UI.Diagnostics;

internal sealed class TextDiagnosticToolTipService
{
	private readonly Action? _onDiagnosticsChanged;
	private IReadOnlyList<Diagnostic> _diagnostics = [];

	public TextDiagnosticToolTipService(Action? onDiagnosticsChanged = null) => _onDiagnosticsChanged = onDiagnosticsChanged;

	public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

	public void SetDiagnostics(IReadOnlyList<Diagnostic>? diagnostics)
	{
		_diagnostics = diagnostics ?? [];
		_onDiagnosticsChanged?.Invoke();
	}

	public bool ClearDiagnostics()
	{
		if (_diagnostics.Count == 0)
			return false;

		_diagnostics = [];
		_onDiagnosticsChanged?.Invoke();
		return true;
	}

	public bool TryGetDiagnosticInfo(
		TextDocument document,
		int hoveredOffset,
		bool liveErrorUnderlining,
		bool allowLineFallback,
		[NotNullWhen(true)] out Diagnostic? info)
	{
		ArgumentNullException.ThrowIfNull(document);

		info = null;

		if (!liveErrorUnderlining || _diagnostics.Count == 0)
			return false;

		DocumentLine line = document.GetLineByOffset(document.ClampOffset(hoveredOffset));
		IReadOnlyList<Diagnostic> hoveredDiagnostics = SelectHoverDiagnostics(
			_diagnostics,
			hoveredOffset,
			allowLineFallback ? new TextRange(line.Offset, Math.Max(line.Length, 1)) : null);

		if (hoveredDiagnostics.Count == 0)
			return false;

		DiagnosticSeverity severity = hoveredDiagnostics.Min(diagnostic => diagnostic.Severity);

		string? message = BuildCombinedMessage(hoveredDiagnostics);

		if (string.IsNullOrWhiteSpace(message))
			return false;

		info = new Diagnostic(
			severity,
			message,
			TextRange.FromBounds(
				hoveredDiagnostics.Min(diagnostic => diagnostic.Range.Offset),
				hoveredDiagnostics.Max(diagnostic => diagnostic.Range.EndOffset)));
		return true;
	}

	// The host-side hover selection policy: an exact-offset hit wins; the containing-line range is only
	// consulted when the exact offset has no diagnostic. Both primitives live in the shared package and
	// are composed here, because the composite policy is a tooltip presentation decision.
	private static IReadOnlyList<Diagnostic> SelectHoverDiagnostics(
		IReadOnlyList<Diagnostic> diagnostics,
		int hoveredOffset,
		TextRange? lineFallbackRange)
	{
		IReadOnlyList<Diagnostic> exactMatches = SelectDiagnosticsAtOffset(diagnostics, hoveredOffset);

		if (exactMatches.Count > 0 || lineFallbackRange is not { } fallbackRange)
			return exactMatches;

		return SelectDiagnosticsForRange(diagnostics, fallbackRange.Offset, fallbackRange.EndOffset);
	}

	// The host owns these two selection primitives now that the shared DiagnosticHitTester helper is gone:
	// a diagnostic matches an offset when its span contains it, and a range when the two spans intersect.
	// Matches are ordered by start offset then end offset.
	private static IReadOnlyList<Diagnostic> SelectDiagnosticsAtOffset(
		IReadOnlyList<Diagnostic> diagnostics,
		int offset)
	{
		List<Diagnostic> matches = [];
		foreach (Diagnostic diagnostic in diagnostics)
		{
			if (diagnostic.ContainsOffset(offset))
				matches.Add(diagnostic);
		}

		return OrderDiagnostics(matches);
	}

	private static IReadOnlyList<Diagnostic> SelectDiagnosticsForRange(
		IReadOnlyList<Diagnostic> diagnostics,
		int startOffset,
		int endOffset)
	{
		List<Diagnostic> matches = [];
		foreach (Diagnostic diagnostic in diagnostics)
		{
			if (diagnostic.Range.Intersects(TextRange.FromBounds(startOffset, endOffset)))
				matches.Add(diagnostic);
		}

		return OrderDiagnostics(matches);
	}

	private static IReadOnlyList<Diagnostic> OrderDiagnostics(List<Diagnostic> matches)
	{
		matches.Sort(static (left, right) =>
		{
			int byStartOffset = left.Range.Offset.CompareTo(right.Range.Offset);

			return byStartOffset != 0 ? byStartOffset : left.Range.EndOffset.CompareTo(right.Range.EndOffset);
		});

		return matches;
	}

	private static string? BuildCombinedMessage(IReadOnlyList<Diagnostic> diagnostics)
	{
		string message = string.Join(
			"\n\n",
			diagnostics
				.Select(FormatDiagnostic)
				.Where(text => !string.IsNullOrWhiteSpace(text))
				.Distinct(StringComparer.Ordinal));

		return string.IsNullOrWhiteSpace(message) ? null : message;
	}

	private static string FormatDiagnostic(Diagnostic diagnostic)
	{
		string message = TextDiagnosticMessageFormatter.FormatMessage(diagnostic, GetSeverityLabel);

		if (string.IsNullOrWhiteSpace(message))
			return message;

		string attribution = GetSourceAttribution(diagnostic);

		return attribution.Length == 0 ? message : message + "\n\n" + attribution;
	}

	private static string GetSourceAttribution(Diagnostic diagnostic)
	{
		string? source = diagnostic.Source;
		string? code = diagnostic.Code;

		if (source is null && code is null)
			return string.Empty;

		if (source is null)
			return "(" + code + ")";

		return code is null ? source : source + " (" + code + ")";
	}

	private static string GetSeverityLabel(DiagnosticSeverity severity)
		=> TextDiagnosticMessageFormatter.GetLabel(severity);
}
