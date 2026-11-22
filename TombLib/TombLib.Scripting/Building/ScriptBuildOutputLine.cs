using Nickelony.CodeKit.Text.Diagnostics;

namespace TombLib.Scripting.Building;

/// <summary>
/// One line of build output.
/// </summary>
/// <param name="Text">The text of the line. Output of an external compiler is passed through as it is.</param>
/// <param name="Severity">The severity of the line; <see cref="DiagnosticSeverity.Information"/> for ordinary output.</param>
public sealed record ScriptBuildOutputLine(string Text, DiagnosticSeverity Severity = DiagnosticSeverity.Information);
