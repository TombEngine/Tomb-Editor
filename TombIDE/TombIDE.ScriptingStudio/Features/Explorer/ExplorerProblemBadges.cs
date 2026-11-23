using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.TreeList;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.ScriptingStudio.Features.Problems;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The problem badges of the File Explorer (plan T29, phase 7): a file with errors or warnings shows their count, and so does every folder above it.
/// </summary>
/// <remarks>
/// <para>
/// The badge is the number of errors when the file has any, else the number of warnings; the tooltip says both. A folder shows the sum of the files below it
/// (<see cref="TreeListDecoration.PropagatesToAncestors"/>). Messages and hints count for nothing: the badge is for what stops a build or deserves a look.
/// The counts follow the tracker of <see cref="ProblemsService"/>, one rebuild for a burst of changes.
/// </para>
/// </remarks>
internal sealed class ExplorerProblemBadges : ITreeListDecorationSource<string>, IDisposable
{
	private readonly ProblemsService _problems;
	private readonly ILocalizationService _localization;

	private Dictionary<string, (int Errors, int Warnings)> _counts = new(StringComparer.OrdinalIgnoreCase);
	private bool _isDirty = true;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="ExplorerProblemBadges"/> class.
	/// </summary>
	/// <param name="problems">The problems of the project.</param>
	/// <param name="localization">The localization service.</param>
	public ExplorerProblemBadges(ProblemsService problems, ILocalizationService localization)
	{
		_problems = problems;
		_localization = localization;

		problems.Tracker.Changed += HandleChanged;
	}

	/// <inheritdoc/>
	public event EventHandler? DecorationsChanged;

	/// <inheritdoc/>
	public TreeListDecoration? GetDecoration(string key)
	{
		Rebuild();

		if (!_counts.TryGetValue(Path.GetFullPath(key), out (int Errors, int Warnings) counts) || counts.Errors + counts.Warnings == 0)
			return null;

		return new TreeListDecoration
		{
			Badge = (counts.Errors > 0 ? counts.Errors : counts.Warnings).ToString(System.Globalization.CultureInfo.CurrentCulture),
			Tooltip = _localization.Format("~TombIDE.Problems.Badge", counts.Errors, counts.Warnings),
			PropagatesToAncestors = true
		};
	}

	/// <inheritdoc/>
	public IReadOnlyList<string> GetPropagatingKeys()
	{
		Rebuild();

		return [.. _counts.Where(static pair => pair.Value.Errors + pair.Value.Warnings > 0).Select(static pair => pair.Key)];
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_problems.Tracker.Changed -= HandleChanged;
	}

	private void HandleChanged(object? sender, EventArgs e)
	{
		_isDirty = true;

		DecorationsChanged?.Invoke(this, EventArgs.Empty);
	}

	private void Rebuild()
	{
		if (!_isDirty)
			return;

		_isDirty = false;

		Dictionary<string, (int Errors, int Warnings)> counts = new(StringComparer.OrdinalIgnoreCase);

		foreach (ProblemEntry entry in Flatten(_problems.Tracker.Groups).DistinctBy(static entry => (entry.DocumentUri, entry.Range, entry.Severity, entry.Message)))
		{
			if (entry.DocumentUri.LocalPath is not { } path || entry.Severity is not (DiagnosticSeverity.Error or DiagnosticSeverity.Warning))
				continue;

			counts.TryGetValue(path, out (int Errors, int Warnings) current);

			counts[path] = entry.Severity == DiagnosticSeverity.Error ? (current.Errors + 1, current.Warnings) : (current.Errors, current.Warnings + 1);
		}

		_counts = counts;
	}

	private static IEnumerable<ProblemEntry> Flatten(IReadOnlyList<ProblemGroup> groups)
	{
		foreach (ProblemGroup group in groups)
		{
			foreach (ProblemEntry entry in group.Entries)
				yield return entry;

			foreach (ProblemEntry entry in Flatten(group.Children))
				yield return entry;
		}
	}
}
