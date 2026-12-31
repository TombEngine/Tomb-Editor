using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using System;
using TombIDE.Extensions;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Extensions;
using TextRange = TombIDE.Extensions.TextRange;
using StudioProblem = TombLib.Scripting.Building.ScriptProblem;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Translates between the script files and places of the script editor, which counts from zero, and those that extensions know, which count from one.
/// </summary>
internal static class ScriptCopies
{
	/// <summary>
	/// Copies a script file.
	/// </summary>
	/// <param name="project">The project of the file.</param>
	/// <param name="file">The file.</param>
	/// <returns>The copy.</returns>
	public static ScriptFile Copy(ProjectId project, StudioScriptFile file)
		=> new(project, file.Path) { Language = file.LanguageId, IsOpen = file.IsOpen, HasUnsavedChanges = file.HasUnsavedChanges, IsReadOnly = file.IsReadOnly };

	/// <summary>
	/// Copies the file that the user works in.
	/// </summary>
	/// <param name="project">The project of the file.</param>
	/// <param name="active">The file with what the editor shows of it.</param>
	/// <returns>The copy.</returns>
	public static ActiveScript Copy(ProjectId project, StudioActiveScript active)
		=> new(Copy(project, active.File), active.Selection is { } selection ? ToTextRange(selection) : null)
		{
			Caret = active.Caret is { } caret ? ToTextPlace(caret) : null,
			VisibleLines = active.VisibleLines is { } lines ? new LineRange(lines.First + 1, lines.Last + 1) : null
		};

	/// <summary>
	/// Copies a line of the Problems list.
	/// </summary>
	/// <param name="problem">The line.</param>
	/// <returns>The copy.</returns>
	public static ScriptProblem Copy(StudioProblem problem)
		=> new(problem.FilePath, problem.Range is { } range ? ToTextRange(range) : null, ToKind(problem.Severity), problem.Message) { Source = problem.Source, Code = problem.Code };

	/// <summary>
	/// Makes a line of the Problems list.
	/// </summary>
	/// <param name="problem">What the extension says.</param>
	/// <param name="filePath">The full path of the file, or <see langword="null"/>.</param>
	/// <param name="source">The name of the extension.</param>
	/// <returns>The line.</returns>
	public static StudioProblem ToStudioProblem(ScriptProblem problem, string? filePath, string source)
		=> new(filePath, problem.Range is { } range ? ToStudioRange(range) : null, ToSeverity(problem.Kind), problem.Message, source, problem.Code);

	/// <summary>
	/// Translates a part of a text for an extension.
	/// </summary>
	/// <param name="range">The part.</param>
	/// <returns>The part, with lines and columns from one.</returns>
	public static TextRange ToTextRange(TextPositionRange range)
		=> new(ToTextPlace(range.Start), ToTextPlace(range.End));

	private static TextPlace ToTextPlace(TextPosition position)
		=> new(position.Line + 1, position.Character + 1);

	/// <summary>
	/// Translates a part of a text for the script editor.
	/// </summary>
	/// <param name="range">The part.</param>
	/// <returns>The part, with lines and columns from zero.</returns>
	/// <exception cref="ArgumentException">A line or a column is smaller than one, or the end is before the start.</exception>
	public static TextPositionRange ToStudioRange(TextRange range)
	{
		if (Math.Min(Math.Min(range.Start.Line, range.Start.Column), Math.Min(range.End.Line, range.End.Column)) < 1)
			throw new ArgumentException("The lines and the columns of a text start at 1.", nameof(range));

		if (range.End.CompareTo(range.Start) < 0)
			throw new ArgumentException("The end of the range is before its start.", nameof(range));

		return new TextPositionRange(new TextPosition(range.Start.Line - 1, range.Start.Column - 1), new TextPosition(range.End.Line - 1, range.End.Column - 1));
	}

	/// <summary>
	/// Translates why a file was not checked.
	/// </summary>
	/// <param name="reason">The reason of the script editor.</param>
	/// <returns>The reason for an extension.</returns>
	public static UncheckedReason ToReason(StudioUncheckedReason reason) => reason switch
	{
		StudioUncheckedReason.Missing => UncheckedReason.NoSuchFile,
		StudioUncheckedReason.NoChecks => UncheckedReason.NoChecks,
		StudioUncheckedReason.NotOpen => UncheckedReason.NotOpen,
		StudioUncheckedReason.NotUsed => UncheckedReason.NotUsed,
		StudioUncheckedReason.Stopped => UncheckedReason.StoppedAtError,
		StudioUncheckedReason.NotConfirmed => UncheckedReason.NotConfirmed,
		StudioUncheckedReason.NotInTime => UncheckedReason.NotInTime,
		_ => UncheckedReason.Failed
	};

	private static MessageKind ToKind(DiagnosticSeverity severity) => severity switch
	{
		DiagnosticSeverity.Error => MessageKind.Error,
		DiagnosticSeverity.Warning => MessageKind.Warning,
		_ => MessageKind.Information
	};

	private static DiagnosticSeverity ToSeverity(MessageKind kind) => kind switch
	{
		MessageKind.Error => DiagnosticSeverity.Error,
		MessageKind.Warning => DiagnosticSeverity.Warning,
		_ => DiagnosticSeverity.Information
	};
}
