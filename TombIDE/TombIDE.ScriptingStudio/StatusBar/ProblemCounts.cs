using System;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The number of errors and warnings that the status bar shows. The Problems slice (phase 7) sets it whenever the problems of the project
/// change; until then it reads zero.
/// </summary>
internal sealed class ProblemCounts
{
	/// <summary>
	/// Occurs when a count changed.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>Gets the number of errors.</summary>
	public int Errors { get; private set; }

	/// <summary>Gets the number of warnings.</summary>
	public int Warnings { get; private set; }

	/// <summary>
	/// Sets both counts.
	/// </summary>
	/// <param name="errors">The number of errors.</param>
	/// <param name="warnings">The number of warnings.</param>
	public void Set(int errors, int warnings)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(errors);
		ArgumentOutOfRangeException.ThrowIfNegative(warnings);

		if (errors == Errors && warnings == Warnings)
			return;

		Errors = errors;
		Warnings = warnings;
		Changed?.Invoke(this, EventArgs.Empty);
	}
}
