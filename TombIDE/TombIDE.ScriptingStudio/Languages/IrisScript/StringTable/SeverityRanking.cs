using Nickelony.CodeKit.Text.Diagnostics;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;

/// <summary>
/// Orders the severities of diagnostics, which the enum does not: its underlying values are not a ranking (<see cref="DiagnosticSeverity.None"/> has the lowest one).
/// </summary>
internal static class SeverityRanking
{
	/// <summary>
	/// Gets the rank of a severity: the higher, the worse. Error, Warning, Information, Hint, then None.
	/// </summary>
	/// <param name="severity">The severity.</param>
	/// <returns>The rank.</returns>
	public static int Rank(DiagnosticSeverity severity)
		=> severity switch
		{
			DiagnosticSeverity.Error => 4,
			DiagnosticSeverity.Warning => 3,
			DiagnosticSeverity.Information => 2,
			DiagnosticSeverity.Hint => 1,
			_ => 0
		};

	/// <summary>
	/// Gets the worst of some severities.
	/// </summary>
	/// <param name="severities">The severities.</param>
	/// <returns>The worst, or <see langword="null"/> when there is none.</returns>
	public static DiagnosticSeverity? Worst(IEnumerable<DiagnosticSeverity> severities)
	{
		DiagnosticSeverity? worst = null;

		foreach (DiagnosticSeverity severity in severities)
		{
			if (worst is null || Rank(severity) > Rank(worst.Value))
				worst = severity;
		}

		return worst;
	}
}
