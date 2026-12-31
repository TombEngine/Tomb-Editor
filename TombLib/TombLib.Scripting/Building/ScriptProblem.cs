using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;

namespace TombLib.Scripting.Building;

/// <summary>
/// A problem that a builder found in a project: an error or warning, usually tied to a place in a file.
/// </summary>
/// <param name="FilePath">The full path of the file, or <see langword="null"/> when the problem belongs to the project as a whole.</param>
/// <param name="Range">The zero-based line and character range, or <see langword="null"/> when the problem is not tied to a line.</param>
/// <param name="Severity">The severity of the problem.</param>
/// <param name="Message">The message of the problem.</param>
/// <param name="Source">The name of the tool that found the problem, for the source filter of the Problems list.</param>
/// <param name="Code">The stable code of the problem for filtering and display, or <see langword="null"/> when the tool gives none.</param>
public sealed record ScriptProblem(
	string? FilePath,
	TextPositionRange? Range,
	DiagnosticSeverity Severity,
	string Message,
	string Source,
	string? Code = null);
