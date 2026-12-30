using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextDiff;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TextEdit = Nickelony.CodeKit.LanguageFeatures.Editing.TextEdit;

namespace TombIDE.ScriptingStudio.Features.ChangeReview;

/// <summary>
/// A proposed change, as the user reviews it: for each document the hunks of a line diff, every changed line of each hunk, and a choice to apply
/// or leave each hunk.
/// </summary>
/// <remarks>
/// <para>
/// Nothing of the change is left out of the model: a document with two far apart edits has two hunks, a hunk lists all of its removed and added lines, and the view scrolls a long
/// one. What the user applies is exactly the hunks that are accepted, as edits of the text that was diffed.
/// </para>
/// </remarks>
internal sealed partial class ChangeReviewModel : ObservableObject
{
	/// <summary>Whether the user wants the files saved with the change. It starts as no, because a file is written only when the user says so.</summary>
	[ObservableProperty]
	private bool _isSaving;

	/// <summary>
	/// Initializes a new instance of the <see cref="ChangeReviewModel"/> class.
	/// </summary>
	/// <param name="texts">What the window says about the change, which names who proposes it.</param>
	/// <param name="description">The description of the change, as the studio shows it: one short line.</param>
	/// <param name="documents">The documents that the change touches.</param>
	public ChangeReviewModel(ChangeReviewTexts texts, string description, IReadOnlyList<DocumentChange> documents)
	{
		Texts = texts;
		Description = description;
		Documents = documents;
		Rows = [.. documents.SelectMany(static document => document.GetRows())];
	}

	/// <summary>
	/// Gets what the window says about the change.
	/// </summary>
	public ChangeReviewTexts Texts { get; }

	/// <summary>
	/// Gets a value indicating whether the user can choose to have the files saved with the change.
	/// </summary>
	public bool OffersToSave { get; init; }

	/// <summary>
	/// Gets the description of the change, reduced to one short line (see <see cref="ShownText.OneLine"/>).
	/// </summary>
	public string Description { get; }

	/// <summary>
	/// Gets the documents of the change.
	/// </summary>
	public IReadOnlyList<DocumentChange> Documents { get; }

	/// <summary>
	/// Gets the header of every document, then each hunk of it and the lines of each hunk, as one flat list in the order they are shown, so that the view can virtualize it (a rewrite
	/// of a large script has tens of thousands of lines).
	/// </summary>
	public IReadOnlyList<object> Rows { get; }

	/// <summary>
	/// Gets the number of hunks of every document.
	/// </summary>
	public int HunkCount => Documents.Sum(static document => document.Hunks.Count);

	/// <summary>
	/// Gets the number of hunks that are accepted.
	/// </summary>
	public int AcceptedCount => Documents.Sum(static document => document.Hunks.Count(static hunk => hunk.IsAccepted));

	/// <summary>
	/// Occurs when the user decided: <see langword="true"/> for apply, <see langword="false"/> for reject.
	/// </summary>
	public event EventHandler<bool>? Decided;

	/// <summary>
	/// Accepts or leaves every hunk of every document.
	/// </summary>
	/// <param name="accepted"><see langword="true"/> to accept, <see langword="false"/> to leave.</param>
	public void SetAll(bool accepted)
	{
		foreach (ChangeHunk hunk in Documents.SelectMany(static document => document.Hunks))
			hunk.IsAccepted = accepted;
	}

	[RelayCommand]
	private void Apply()
		=> Decided?.Invoke(this, true);

	[RelayCommand]
	private void Reject()
		=> Decided?.Invoke(this, false);

	[RelayCommand]
	private void SelectAll()
		=> SetAll(true);

	[RelayCommand]
	private void SelectNone()
		=> SetAll(false);
}

/// <summary>
/// The hunks of one document of a proposed change.
/// </summary>
internal sealed class DocumentChange
{
	private static readonly TimeSpan s_diffBudget = TimeSpan.FromSeconds(3);

	private readonly DiffResult _diff;
	private readonly List<(ChangeHunk Hunk, DiffHunk Source)> _pairs = [];

	private DocumentChange(DocumentUri documentUri, string displayPath, string oldText, string newText, DiffResult diff)
	{
		DocumentUri = documentUri;
		DisplayPath = displayPath;
		OldText = oldText;
		NewText = newText;
		_diff = diff;
	}

	/// <summary>
	/// Gets the document.
	/// </summary>
	public DocumentUri DocumentUri { get; }

	/// <summary>
	/// Gets the path that the header of the document shows: relative to the script folder, or the full path for a file that is not below it.
	/// </summary>
	public string DisplayPath { get; }

	/// <summary>
	/// Gets the text that the review diffed against.
	/// </summary>
	public string OldText { get; }

	/// <summary>
	/// Gets the proposed text.
	/// </summary>
	public string NewText { get; }

	/// <summary>
	/// Gets the hunks, in the order of the document. A document that the proposal leaves as it is has none.
	/// </summary>
	public IReadOnlyList<ChangeHunk> Hunks => [.. _pairs.Select(static pair => pair.Hunk)];

	/// <summary>
	/// Gets the number of hunks that are accepted.
	/// </summary>
	public int AcceptedCount => _pairs.Count(static pair => pair.Hunk.IsAccepted);

	/// <summary>
	/// Makes the hunks of the change from one text to the other. The work is pure data, so it may run on any thread.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="displayPath">The path to show in the header of the document.</param>
	/// <param name="oldText">The text of the document now.</param>
	/// <param name="newText">The proposed text.</param>
	/// <param name="describe">Writes the header of a hunk from its first line (counted from 1), the number of lines it removes and the number it adds.</param>
	/// <returns>The change.</returns>
	public static DocumentChange Create(DocumentUri documentUri, string displayPath, string oldText, string newText, Func<int, int, int, string> describe)
	{
		// A diff that ran out of its time budget is still a valid diff, only less fine: it never leaves a changed line out.
		DiffResult diff = LineDiffer.Compare(oldText, newText, DiffOptions.Default with { ComputeInlineChanges = false, MaxComputationTime = s_diffBudget });
		var change = new DocumentChange(documentUri, displayPath, oldText, newText, diff);

		foreach (DiffHunk source in diff.Hunks)
			change._pairs.Add((ChangeHunk.Create(diff, source, describe), source));

		return change;
	}

	/// <summary>
	/// Gets the text edits that apply the accepted hunks. All of them refer to <see cref="OldText"/>, so they go into the document together.
	/// </summary>
	/// <returns>The edits, in the order of the document.</returns>
	public IReadOnlyList<TextEdit> GetAcceptedEdits()
	{
		var edits = new List<TextEdit>();
		TextLineMap? lineMap = null;

		foreach ((ChangeHunk hunk, DiffHunk source) in _pairs)
		{
			if (!hunk.IsAccepted)
				continue;

			// One line index serves every edit; a scan from the start of the text for each of them is quadratic in a large document.
			lineMap ??= TextLineMap.Build(OldText);

			DiffEdit edit = _diff.GetStageEdit(source);
			TextPositionRange range = lineMap.GetPositionRange(new TextRange(edit.Start, edit.Length));

			edits.Add(new TextEdit(range, edit.NewText));
		}

		return edits;
	}

	/// <summary>
	/// Gets the header of the document, then each hunk with its lines, as one flat list.
	/// </summary>
	/// <returns>The rows, in the order they are shown.</returns>
	public IEnumerable<object> GetRows()
	{
		yield return this;

		foreach ((ChangeHunk hunk, _) in _pairs)
		{
			yield return hunk;

			foreach (ChangeHunkLine line in hunk.Lines)
				yield return line;
		}
	}

	/// <summary>
	/// Gets the text that the document has when the accepted hunks are applied to <see cref="OldText"/>.
	/// </summary>
	/// <returns>The text.</returns>
	public string GetAcceptedText()
	{
		var result = new StringBuilder();
		int position = 0;

		foreach ((ChangeHunk hunk, DiffHunk source) in _pairs)
		{
			if (!hunk.IsAccepted)
				continue;

			DiffEdit edit = _diff.GetStageEdit(source);

			_ = result.Append(OldText, position, edit.Start - position).Append(edit.NewText);
			position = edit.Start + edit.Length;
		}

		return result.Append(OldText, position, OldText.Length - position).ToString();
	}
}

/// <summary>
/// One region of change in a document: the lines that go and the lines that come, and whether the user applies it.
/// </summary>
internal sealed partial class ChangeHunk : ObservableObject
{
	[ObservableProperty]
	private bool _isAccepted = true;

	private ChangeHunk(int firstLine, string header, IReadOnlyList<ChangeHunkLine> lines)
	{
		FirstLine = firstLine;
		Header = header;
		Lines = lines;
	}

	/// <summary>
	/// Gets the first line of the hunk in the old text, counted from 1; for an insertion it is the line before which the text comes.
	/// </summary>
	public int FirstLine { get; }

	/// <summary>
	/// Gets the header of the hunk: where it is and how much it removes and adds.
	/// </summary>
	public string Header { get; }

	/// <summary>
	/// Gets every removed and every added line of the hunk, removed first.
	/// </summary>
	public IReadOnlyList<ChangeHunkLine> Lines { get; }

	internal static ChangeHunk Create(DiffResult diff, DiffHunk source, Func<int, int, int, string> describe)
	{
		List<(string Text, string Terminator)> removed = [.. Enumerable.Range(source.Original.Start, source.Original.Count).Select(i => Split(diff.OriginalLines[i]))];
		List<(string Text, string Terminator)> added = [.. Enumerable.Range(source.Modified.Start, source.Modified.Count).Select(i => Split(diff.ModifiedLines[i]))];
		Dictionary<string, HashSet<string>> removedTerminators = TerminatorsOf(removed);
		Dictionary<string, HashSet<string>> addedTerminators = TerminatorsOf(added);
		List<ChangeHunkLine> lines = new(removed.Count + added.Count);

		lines.AddRange(removed.Select(line => new ChangeHunkLine(ChangeHunkLineKind.Removed, "- ", Show(line, addedTerminators))));
		lines.AddRange(added.Select(line => new ChangeHunkLine(ChangeHunkLineKind.Added, "+ ", Show(line, removedTerminators))));

		int first = source.Original.Start + 1;
		string header = describe(first, source.Original.Count, source.Modified.Count);

		return new ChangeHunk(first, header, lines);
	}

	private static (string Text, string Terminator) Split(string line)
	{
		string text = line.TrimEnd('\r', '\n');

		return (text, line[text.Length..]);
	}

	private static Dictionary<string, HashSet<string>> TerminatorsOf(List<(string Text, string Terminator)> lines)
	{
		Dictionary<string, HashSet<string>> terminators = new(StringComparer.Ordinal);

		foreach ((string text, string terminator) in lines)
		{
			if (!terminators.TryGetValue(text, out HashSet<string>? set))
				terminators[text] = set = [];

			_ = set.Add(terminator);
		}

		return terminators;
	}

	// A line whose text is on the other side too, with only another terminator (CRLF to LF, a final newline added or taken away), would read as unchanged, so its terminator is written out.
	private static string Show((string Text, string Terminator) line, Dictionary<string, HashSet<string>> opposite)
	{
		string visible = ShownText.Visible(line.Text);

		return opposite.TryGetValue(line.Text, out HashSet<string>? others) && !others.Contains(line.Terminator) ? visible + DescribeTerminator(line.Terminator) : visible;
	}

	private static string DescribeTerminator(string terminator)
		=> terminator switch
		{
			"\r\n" => "<CRLF>",
			"\n" => "<LF>",
			"\r" => "<CR>",
			"" => "<no newline>",
			_ => "<" + ShownText.Visible(terminator) + ">"
		};
}

/// <summary>
/// The kind of a line of a hunk.
/// </summary>
internal enum ChangeHunkLineKind
{
	/// <summary>The line is in the document now and goes.</summary>
	Removed,

	/// <summary>The line comes with the change.</summary>
	Added
}

/// <summary>
/// One line of a hunk, as it is shown.
/// </summary>
/// <param name="Kind">Whether the line goes or comes.</param>
/// <param name="Marker">The marker in front of the line.</param>
/// <param name="Text">The text of the line, with control characters made visible.</param>
internal sealed record ChangeHunkLine(ChangeHunkLineKind Kind, string Marker, string Text);

/// <summary>
/// A text that comes from outside the studio, made safe to show to the user.
/// </summary>
internal static class ShownText
{
	private const int DefaultMaxLength = 160;

	/// <summary>
	/// Reduces a text to one short line: control characters, line breaks and characters that change the direction of the text become spaces, runs of spaces
	/// become one, and what is longer than the limit is cut.
	/// </summary>
	/// <param name="text">The text, or <see langword="null"/>.</param>
	/// <param name="maxLength">The longest result, the cut mark included.</param>
	/// <returns>The line; empty for no text.</returns>
	public static string OneLine(string? text, int maxLength = DefaultMaxLength)
	{
		if (string.IsNullOrWhiteSpace(text))
			return string.Empty;

		var result = new StringBuilder(Math.Min(text.Length, maxLength + 3));
		bool space = true;
		int i = 0;

		while (i < text.Length)
		{
			bool hidden = IsHidden(text, i, out int length);

			if (hidden || IsWhiteSpace(text, i))
			{
				if (!space)
					_ = result.Append(' ');

				space = true;
			}
			else
			{
				_ = result.Append(text, i, length);
				space = false;
			}

			i += length;
		}

		string line = result.ToString().TrimEnd();

		if (line.Length <= maxLength)
			return line;

		// A cut never splits a surrogate pair.
		int cut = Math.Max(0, maxLength - 3);

		if (cut > 0 && char.IsHighSurrogate(line[cut - 1]))
			cut--;

		return string.Concat(line.AsSpan(0, cut), "...");
	}

	/// <summary>
	/// Shows a line of a document: a control character, a character that changes the direction of the text, a format character beyond the first plane (the tag characters
	/// U+E0000 to U+E007F that hide a message in a text are two UTF-16 units each) or a filler that renders blank is written as its code, so a change that hides in one is seen.
	/// </summary>
	/// <param name="line">The line, with no line break.</param>
	/// <returns>The text to show.</returns>
	public static string Visible(string line)
	{
		StringBuilder? result = null;
		int i = 0;

		while (i < line.Length)
		{
			bool hidden = IsHidden(line, i, out int length) && line[i] != '\t';

			if (hidden)
			{
				result ??= new StringBuilder(line, 0, i, line.Length + 8);

				_ = result.Append("<U+").Append(ScalarAt(line, i, out _).ToString("X4", CultureInfo.InvariantCulture)).Append('>');
			}
			else
			{
				_ = result?.Append(line, i, length);
			}

			i += length;
		}

		return result?.ToString() ?? line;
	}

	// The scalar value at an index and how many UTF-16 units it takes; a lone surrogate is its own unit and is returned as it is.
	private static int ScalarAt(string text, int index, out int length)
	{
		if (Rune.DecodeFromUtf16(text.AsSpan(index), out Rune rune, out length) == OperationStatus.Done)
			return rune.Value;

		length = 1;

		return text[index];
	}

	// Tells whether the character at an index is one that the user cannot see as itself: a control or format character, a line or paragraph separator, a lone surrogate or a
	// filler that renders blank.
	private static bool IsHidden(string text, int index, out int length)
	{
		int value = ScalarAt(text, index, out length);

		if (value is >= 0xD800 and <= 0xDFFF)
			return true;

		var rune = new Rune(value);

		return Rune.IsControl(rune)
			|| Rune.GetUnicodeCategory(rune) is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator
			|| value is 0x115F or 0x1160 or 0x3164 or 0xFFA0;
	}

	private static bool IsWhiteSpace(string text, int index)
		=> Rune.DecodeFromUtf16(text.AsSpan(index), out Rune rune, out _) == OperationStatus.Done && Rune.IsWhiteSpace(rune);
}
