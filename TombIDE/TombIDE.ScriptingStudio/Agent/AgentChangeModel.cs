using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextDiff;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TextEdit = Nickelony.CodeKit.LanguageFeatures.Editing.TextEdit;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The change that an agent proposes, as the user reviews it (plan T7, phase 10): for each document the hunks of a line diff, every changed line of each hunk, and a choice to apply
/// or leave each hunk.
/// </summary>
/// <remarks>
/// <para>
/// Nothing of the change is left out of the model: a document with two far apart edits has two hunks, a hunk lists all of its removed and added lines, and the view scrolls a long
/// one. What the user applies is exactly the hunks that are accepted, as edits of the text that was diffed.
/// </para>
/// </remarks>
internal sealed partial class AgentChangeModel : ObservableObject
{
	/// <summary>
	/// Initializes a new instance of the <see cref="AgentChangeModel"/> class.
	/// </summary>
	/// <param name="description">The description that the agent gave the change, as the studio shows it: one short line.</param>
	/// <param name="documents">The documents that the change touches.</param>
	public AgentChangeModel(string description, IReadOnlyList<AgentDocumentChange> documents)
	{
		Description = description;
		Documents = documents;
	}

	/// <summary>
	/// Gets the description of the agent, reduced to one short line (see <see cref="AgentText.OneLine"/>).
	/// </summary>
	public string Description { get; }

	/// <summary>
	/// Gets the documents of the change.
	/// </summary>
	public IReadOnlyList<AgentDocumentChange> Documents { get; }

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
		foreach (AgentHunk hunk in Documents.SelectMany(static document => document.Hunks))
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
internal sealed class AgentDocumentChange
{
	private readonly DiffResult _diff;
	private readonly List<(AgentHunk Hunk, DiffHunk Source)> _pairs = [];

	private AgentDocumentChange(DocumentUri documentUri, string fileName, string oldText, string newText, DiffResult diff)
	{
		DocumentUri = documentUri;
		FileName = fileName;
		OldText = oldText;
		NewText = newText;
		_diff = diff;
	}

	/// <summary>
	/// Gets the document.
	/// </summary>
	public DocumentUri DocumentUri { get; }

	/// <summary>
	/// Gets the name of the file, which the header of the document shows.
	/// </summary>
	public string FileName { get; }

	/// <summary>
	/// Gets the text that the review diffed against.
	/// </summary>
	public string OldText { get; }

	/// <summary>
	/// Gets the text that the agent proposes.
	/// </summary>
	public string NewText { get; }

	/// <summary>
	/// Gets the hunks, in the order of the document. A document that the proposal leaves as it is has none.
	/// </summary>
	public IReadOnlyList<AgentHunk> Hunks => [.. _pairs.Select(static pair => pair.Hunk)];

	/// <summary>
	/// Gets the number of hunks that are accepted.
	/// </summary>
	public int AcceptedCount => _pairs.Count(static pair => pair.Hunk.IsAccepted);

	/// <summary>
	/// Makes the hunks of the change from one text to the other.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="fileName">The name of the file.</param>
	/// <param name="oldText">The text of the document now.</param>
	/// <param name="newText">The proposed text.</param>
	/// <param name="describe">Writes the header of a hunk from its first line (counted from 1), the number of lines it removes and the number it adds.</param>
	/// <returns>The change.</returns>
	public static AgentDocumentChange Create(DocumentUri documentUri, string fileName, string oldText, string newText, Func<int, int, int, string> describe)
	{
		// A diff that ran out of its time budget is still a valid diff, only less fine: it never leaves a changed line out.
		DiffResult diff = LineDiffer.Compare(oldText, newText, DiffOptions.Default with { ComputeInlineChanges = false, MaxComputationTime = TimeSpan.FromSeconds(10) });
		var change = new AgentDocumentChange(documentUri, fileName, oldText, newText, diff);

		foreach (DiffHunk source in diff.Hunks)
			change._pairs.Add((AgentHunk.Create(diff, source, describe), source));

		return change;
	}

	/// <summary>
	/// Gets the text edits that apply the accepted hunks. All of them refer to <see cref="OldText"/>, so they go into the document together.
	/// </summary>
	/// <returns>The edits, in the order of the document.</returns>
	public IReadOnlyList<TextEdit> GetAcceptedEdits()
	{
		var edits = new List<TextEdit>();

		foreach ((AgentHunk hunk, DiffHunk source) in _pairs)
		{
			if (!hunk.IsAccepted)
				continue;

			DiffEdit edit = _diff.GetStageEdit(source);
			TextPositionRange range = TextLineMap.GetPositionRange(OldText.AsSpan(), new TextRange(edit.Start, edit.Length));

			edits.Add(new TextEdit(range, edit.NewText));
		}

		return edits;
	}

	/// <summary>
	/// Gets the text that the document has when the accepted hunks are applied to <see cref="OldText"/>.
	/// </summary>
	/// <returns>The text.</returns>
	public string GetAcceptedText()
	{
		var result = new StringBuilder();
		int position = 0;

		foreach ((AgentHunk hunk, DiffHunk source) in _pairs)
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
internal sealed partial class AgentHunk : ObservableObject
{
	[ObservableProperty]
	private bool _isAccepted = true;

	private AgentHunk(int firstLine, string header, IReadOnlyList<AgentHunkLine> lines)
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
	public IReadOnlyList<AgentHunkLine> Lines { get; }

	internal static AgentHunk Create(DiffResult diff, DiffHunk source, Func<int, int, int, string> describe)
	{
		var lines = new List<AgentHunkLine>();

		for (int i = source.Original.Start; i < source.Original.End; i++)
			lines.Add(new AgentHunkLine(AgentHunkLineKind.Removed, "- ", AgentText.Visible(TrimTerminator(diff.OriginalLines[i]))));

		for (int i = source.Modified.Start; i < source.Modified.End; i++)
			lines.Add(new AgentHunkLine(AgentHunkLineKind.Added, "+ ", AgentText.Visible(TrimTerminator(diff.ModifiedLines[i]))));

		int first = source.Original.Start + 1;
		string header = describe(first, source.Original.Count, source.Modified.Count);

		return new AgentHunk(first, header, lines);
	}

	private static string TrimTerminator(string line)
		=> line.TrimEnd('\r', '\n');
}

/// <summary>
/// The kind of a line of a hunk.
/// </summary>
internal enum AgentHunkLineKind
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
internal sealed record AgentHunkLine(AgentHunkLineKind Kind, string Marker, string Text);

/// <summary>
/// The text of an agent, made safe to show to the user.
/// </summary>
internal static class AgentText
{
	private const int DefaultMaxLength = 160;

	/// <summary>
	/// Reduces a text of an agent to one short line: control characters, line breaks and characters that change the direction of the text become spaces, runs of spaces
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

		foreach (char c in text)
		{
			if (char.IsControl(c) || IsFormatting(c) || char.IsWhiteSpace(c))
			{
				if (!space)
					_ = result.Append(' ');

				space = true;

				continue;
			}

			_ = result.Append(c);
			space = false;
		}

		string line = result.ToString().TrimEnd();

		return line.Length <= maxLength ? line : string.Concat(line.AsSpan(0, Math.Max(0, maxLength - 3)), "...");
	}

	/// <summary>
	/// Shows a line of a document: a control character or a character that changes the direction of the text is written as its code, so a change that hides in one is seen.
	/// </summary>
	/// <param name="line">The line, with no line break.</param>
	/// <returns>The text to show.</returns>
	public static string Visible(string line)
	{
		StringBuilder? result = null;

		for (int i = 0; i < line.Length; i++)
		{
			char c = line[i];

			if (c != '\t' && (char.IsControl(c) || IsFormatting(c)))
			{
				result ??= new StringBuilder(line, 0, i, line.Length + 8);

				_ = result.Append("<U+").Append(((int)c).ToString("X4", System.Globalization.CultureInfo.InvariantCulture)).Append('>');
			}
			else
			{
				_ = result?.Append(c);
			}
		}

		return result?.ToString() ?? line;
	}

	private static bool IsFormatting(char c)
		=> char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator;
}
