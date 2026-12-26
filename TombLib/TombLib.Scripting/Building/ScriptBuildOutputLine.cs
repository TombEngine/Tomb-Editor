using Nickelony.CodeKit.Text.Diagnostics;

namespace TombLib.Scripting.Building;

/// <summary>
/// One line of build output.
/// </summary>
/// <param name="Text">The text of the line. Output of an external compiler is passed through as it is.</param>
/// <param name="Severity">The severity of the line; <see cref="DiagnosticSeverity.Information"/> for ordinary output.</param>
/// <param name="SourceFile">The full path of the source file the line is about, or <see langword="null"/> when the builder names none; a host links the line to it.</param>
/// <param name="LineNumber">The one-based line of <paramref name="SourceFile"/> that the line is about, or <see langword="null"/> when the builder names none.</param>
/// <param name="OutputFile">The full path of a file that the build produced (not a source, and possibly binary), or <see langword="null"/>; a host shows it in its folder, never as text.</param>
public sealed record ScriptBuildOutputLine(
	string Text,
	DiagnosticSeverity Severity = DiagnosticSeverity.Information,
	string? SourceFile = null,
	int? LineNumber = null,
	string? OutputFile = null);
