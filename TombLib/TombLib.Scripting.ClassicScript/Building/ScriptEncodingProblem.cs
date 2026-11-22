using Nickelony.CodeKit.Text;
using TombLib.Scripting.Building;
using TombLib.Scripting.IO;
using CodeKitSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;

namespace TombLib.Scripting.ClassicScript.Building;

/// <summary>
/// Turns the failure of a build copy step on a character that Windows-1252 lacks into a problem at that character.
/// </summary>
internal static class ScriptEncodingProblem
{
	/// <summary>
	/// Creates the problem of an encoding failure.
	/// </summary>
	/// <param name="exception">The failure, which names the file, the line and the position.</param>
	/// <param name="source">The name of the tool for the source filter of the Problems list.</param>
	/// <returns>An error on the one character, in the file that holds it.</returns>
	public static ScriptProblem Create(ScriptEncodingException exception, string source)
	{
		var start = new TextPosition(exception.Line - 1, exception.Character - 1);
		var end = new TextPosition(start.Line, start.Character + exception.Text.Length);

		return new ScriptProblem(exception.FilePath, new TextPositionRange(start, end), CodeKitSeverity.Error, exception.Message, source);
	}
}
