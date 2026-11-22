using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using System;
using TombLib.Scripting.Building;
using TombLib.Scripting.Editing;
using CodeKitSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;
using NgSeverity = TRNGScriptCompiler.DiagnosticSeverity;
using TRNGScriptCompiler;
using TRNGScriptCompiler.LanguageService;

namespace TombLib.Scripting.ClassicScript.Building;

/// <summary>
/// Maps the diagnostics of NG_Scripter.NET to build problems and editor diagnostics.
/// </summary>
/// <remarks>
/// A diagnostic has a one-based line and a zero-based UTF-16 column and length within the physical source line. A column and
/// length of <c>0</c> mean the whole line, a length of <c>0</c> alone means the rest of the line, and a line ends where its
/// comment starts. The mapper reads these rules against the text of the file, never by searching for the message.
/// </remarks>
internal static class NgScripterDiagnosticMapper
{
	/// <summary>
	/// The name of the source, for the source filter of the Problems list.
	/// </summary>
	public const string SourceName = "NG_Scripter.NET";

	private static readonly CommentSyntax s_commentSyntax = new(";", null, StringLiteralStyles.None);

	/// <summary>
	/// Converts a compiler severity.
	/// </summary>
	/// <param name="severity">The severity of NG_Scripter.NET.</param>
	/// <returns>The matching severity of the editor libraries.</returns>
	public static CodeKitSeverity ToSeverity(NgSeverity severity) => severity switch
	{
		NgSeverity.Error => CodeKitSeverity.Error,
		NgSeverity.Warning => CodeKitSeverity.Warning,
		_ => CodeKitSeverity.Hint
	};

	/// <summary>
	/// Gets the range a diagnostic marks in the text of its file.
	/// </summary>
	/// <param name="diagnostic">The diagnostic; it needs a line number.</param>
	/// <param name="text">The text of the file the diagnostic points at.</param>
	/// <returns>The offset range, or <see langword="null"/> when the diagnostic is not tied to a line.</returns>
	public static TextRange? GetRange(CompilerDiagnostic diagnostic, ITextSnapshot text)
	{
		if (diagnostic.LineNumber is not { } lineNumber)
			return null;

		ITextLine line = text.GetLineByNumber(Math.Clamp(lineNumber, 1, text.LineCount));
		int column = Math.Clamp(diagnostic.Column, 0, line.Length);
		int codeEnd = GetCodeEnd(text, line);

		int end = diagnostic.Length > 0
			? Math.Min(column + diagnostic.Length, line.Length)
			: Math.Max(column, codeEnd);

		return new TextRange(line.Offset + column, end - column);
	}

	/// <summary>
	/// Creates the build problem of a diagnostic.
	/// </summary>
	/// <param name="diagnostic">The diagnostic.</param>
	/// <param name="text">The text of the file the diagnostic points at, or <see langword="null"/> when it cannot be read.</param>
	/// <returns>The problem with the stable code of the diagnostic; without a text its range is empty at the line and column.</returns>
	public static ScriptProblem ToProblem(CompilerDiagnostic diagnostic, ITextSnapshot? text)
	{
		TextPositionRange? range = null;

		if (diagnostic.LineNumber is { } lineNumber)
		{
			TextRange? textRange = text is null ? null : GetRange(diagnostic, text);

			range = textRange is { } found && text is not null
				? new TextPositionRange(SnapshotEdits.GetPosition(text, found.Offset), SnapshotEdits.GetPosition(text, found.EndOffset))
				: new TextPositionRange(new TextPosition(lineNumber - 1, diagnostic.Column), new TextPosition(lineNumber - 1, diagnostic.Column));
		}

		return new ScriptProblem(diagnostic.SourceFile, range, ToSeverity(diagnostic.Severity), diagnostic.Message, SourceName, GetCode(diagnostic));
	}

	/// <summary>
	/// Creates the editor diagnostic of a diagnostic that is tied to a line.
	/// </summary>
	/// <param name="diagnostic">The diagnostic; it needs a line number.</param>
	/// <param name="text">The text of the file the diagnostic points at.</param>
	/// <returns>The editor diagnostic, or <see langword="null"/> when the diagnostic is not tied to a line.</returns>
	public static Diagnostic? ToDiagnostic(CompilerDiagnostic diagnostic, ITextSnapshot text)
		=> GetRange(diagnostic, text) is { } range
			? new Diagnostic(ToSeverity(diagnostic.Severity), diagnostic.Message, range) { Source = SourceName, Code = GetCode(diagnostic) }
			: null;

	// TODO(phase 2 follow-ups, "compiler-emitted codes", T48): this is the only place that reads the code of a diagnostic. The language
	// service maps the message to the code today; when the compiler emits the code itself, this becomes diagnostic.Code.
	internal static string GetCode(CompilerDiagnostic diagnostic)
		=> ClassicScriptDiagnosticCodes.GetCode(diagnostic);

	private static int GetCodeEnd(ITextSnapshot text, ITextLine line)
	{
		string lineText = text.GetText(line.Offset, line.Length);
		TextRange code = CommentOperations.GetCodeRange(lineText, s_commentSyntax);
		int codeEnd = code.Offset + code.Length;

		return codeEnd > 0 ? codeEnd : line.Length;
	}
}
