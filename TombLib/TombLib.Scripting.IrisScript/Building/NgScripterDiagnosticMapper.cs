using IrisScript;
using IrisScript.LanguageService;
using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using System;
using TombLib.Scripting.Building;
using TombLib.Scripting.Editing;
using CodeKitSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;
using NgSeverity = IrisScript.DiagnosticSeverity;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// Maps the diagnostics of IrisScript to build problems and editor diagnostics.
/// </summary>
/// <remarks>
/// A diagnostic has a one-based line and a zero-based UTF-16 column and length within the physical source line. A column and
/// length of <c>0</c> mean the whole line, a length of <c>0</c> alone means the rest of the line, and a line ends where its
/// comment starts. The mapper reads these rules against the text of the file as the compiler read it, never by searching for the
/// message, and moves the range to the text as the editor shows it (see <see cref="NgScripterText"/>).
/// </remarks>
internal static class NgScripterDiagnosticMapper
{
	/// <summary>
	/// The name of the source, for the source filter of the Problems list.
	/// </summary>
	public const string SourceName = "IrisScript";

	private static readonly CommentSyntax s_commentSyntax = new(";", null, StringLiteralStyles.None);

	/// <summary>
	/// Converts a compiler severity.
	/// </summary>
	/// <param name="severity">The severity of IrisScript.</param>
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
	/// Gets the range a diagnostic marks in the text of its file as the editor shows it.
	/// </summary>
	/// <param name="diagnostic">The diagnostic; it needs a line number.</param>
	/// <param name="text">The text of the file the diagnostic points at.</param>
	/// <returns>The offset range in the text of the editor, or <see langword="null"/> when the diagnostic is not tied to a line.</returns>
	public static TextRange? GetRange(CompilerDiagnostic diagnostic, NgScripterText text)
		=> GetRange(diagnostic, text.Compiler) is { } range ? text.ToEditorRange(range) : null;

	/// <summary>
	/// Creates the build problem of a diagnostic.
	/// </summary>
	/// <param name="diagnostic">The diagnostic.</param>
	/// <param name="text">The text of the file the diagnostic points at, or <see langword="null"/> when it cannot be read.</param>
	/// <returns>The problem with the stable code of the diagnostic; without a text its range is empty at the line and column.</returns>
	public static ScriptProblem ToProblem(CompilerDiagnostic diagnostic, ITextSnapshot? text)
		=> ToProblem(diagnostic, text is null ? null : NgScripterText.Of(text));

	/// <summary>
	/// Creates the build problem of a diagnostic.
	/// </summary>
	/// <param name="diagnostic">The diagnostic.</param>
	/// <param name="text">The text of the file the diagnostic points at, or <see langword="null"/> when it cannot be read.</param>
	/// <returns>The problem with the stable code of the diagnostic; without a text its range is empty at the line and column.</returns>
	public static ScriptProblem ToProblem(CompilerDiagnostic diagnostic, NgScripterText? text)
	{
		TextPositionRange? range = null;

		if (diagnostic.LineNumber is { } lineNumber)
		{
			TextRange? textRange = text is null ? null : GetRange(diagnostic, text);

			range = textRange is { } found && text is not null
				? new TextPositionRange(SnapshotEdits.GetPosition(text.Editor, found.Offset), SnapshotEdits.GetPosition(text.Editor, found.EndOffset))
				: new TextPositionRange(new TextPosition(lineNumber - 1, diagnostic.Column), new TextPosition(lineNumber - 1, diagnostic.Column));
		}

		return new ScriptProblem(diagnostic.SourceFile, range, ToSeverity(diagnostic.Severity), diagnostic.Message, SourceName, diagnostic.Code);
	}

	/// <summary>
	/// Creates the editor diagnostic of a diagnostic that is tied to a line.
	/// </summary>
	/// <param name="diagnostic">The diagnostic; it needs a line number.</param>
	/// <param name="text">The text of the file the diagnostic points at.</param>
	/// <returns>The editor diagnostic, or <see langword="null"/> when the diagnostic is not tied to a line.</returns>
	public static Diagnostic? ToDiagnostic(CompilerDiagnostic diagnostic, ITextSnapshot text)
		=> ToDiagnostic(diagnostic, NgScripterText.Of(text));

	/// <summary>
	/// Creates the editor diagnostic of a diagnostic that is tied to a line.
	/// </summary>
	/// <param name="diagnostic">The diagnostic; it needs a line number.</param>
	/// <param name="text">The text of the file the diagnostic points at.</param>
	/// <returns>The editor diagnostic, or <see langword="null"/> when the diagnostic is not tied to a line.</returns>
	public static Diagnostic? ToDiagnostic(CompilerDiagnostic diagnostic, NgScripterText text)
		=> GetRange(diagnostic, text) is { } range
			? new Diagnostic(ToSeverity(diagnostic.Severity), diagnostic.Message, range) { Source = SourceName, Code = diagnostic.Code }
			: null;

	private static int GetCodeEnd(ITextSnapshot text, ITextLine line)
	{
		string lineText = text.GetText(line.Offset, line.Length);
		TextRange code = CommentOperations.GetCodeRange(lineText, s_commentSyntax);
		int codeEnd = code.Offset + code.Length;

		return codeEnd > 0 ? codeEnd : line.Length;
	}
}
