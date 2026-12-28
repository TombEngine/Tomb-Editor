using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Editing;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Checks an edit of script files against the files as they are now, before anything is changed.
/// </summary>
/// <remarks>
/// The files whose text changes are held as documents of the studio, without a tab, so their encoding and their version are known. Who asked for the plan lets go of them
/// (<see cref="OpenedFiles"/>).
/// </remarks>
/// <param name="documents">The documents of the project.</param>
/// <param name="files">Says which files can be changed.</param>
/// <param name="edit">The edit.</param>
internal sealed class ScriptEditPlanner(DocumentSession documents, ScriptFileRules files, StudioScriptEdit edit)
{
	private readonly List<string> _openedFiles = [];
	private readonly List<WorkspaceChange> _changes = [];
	private readonly Dictionary<string, string> _texts = new(StringComparer.OrdinalIgnoreCase);
	private readonly List<string> _movedFiles = [];
	private readonly Dictionary<string, SavedScript> _savedFiles = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Gets the full paths of the files that the plan opened.</summary>
	public IReadOnlyList<string> OpenedFiles => _openedFiles;

	/// <summary>
	/// Checks the edit.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the reading of the files.</param>
	/// <returns>The plan.</returns>
	public async Task<ScriptEditPlan> PlanAsync(CancellationToken cancellationToken)
	{
		if (FindConflict() is { } conflict)
			return Refuse(conflict);

		// The new names and files come last, so a text that is changed is found under the name that it has.
		for (int index = 0; index < edit.Changes.Count; index++)
		{
			StudioScriptEditReport? refusal = edit.Changes[index] switch
			{
				StudioCreateScript create => PlanCreate(create, index),
				StudioRenameScript rename => PlanRename(rename, index),
				_ => null
			};

			if (refusal is not null)
				return Refuse(refusal);
		}

		List<WorkspaceChange> texts = [];

		foreach (IGrouping<string, int> file in Enumerable.Range(0, edit.Changes.Count)
			.Where(index => edit.Changes[index] is StudioReplaceText or StudioSetText)
			.GroupBy(index => files.FindScript(edit.Changes[index].Path)!, StringComparer.OrdinalIgnoreCase))
		{
			if (await PlanTextAsync(file.Key, [.. file], texts, cancellationToken).ConfigureAwait(true) is { } refusal)
				return Refuse(refusal);
		}

		return new ScriptEditPlan { Changes = [.. texts, .. _changes], Texts = _texts, MovedFiles = _movedFiles, SavedFiles = _savedFiles };
	}

	private static ScriptEditPlan Refuse(StudioScriptEditReport refusal)
		=> new() { Refusal = refusal };

	// Parts of one text can be replaced one by one; anything else is the only change of its file, and every path is a script.
	private StudioScriptEditReport? FindConflict()
	{
		Dictionary<string, bool> used = new(StringComparer.OrdinalIgnoreCase);

		for (int index = 0; index < edit.Changes.Count; index++)
		{
			StudioScriptChange change = edit.Changes[index];
			string[] paths = change is StudioRenameScript rename ? [change.Path, rename.NewPath] : [change.Path];

			foreach (string path in paths)
			{
				if (files.FindScript(path) is not { } filePath)
					return new StudioScriptEditReport(StudioScriptEditProblem.NoScript) { Change = index, Path = path };

				if (used.TryGetValue(filePath, out bool isInParts) && !(isInParts && change is StudioReplaceText))
					return Report(StudioScriptEditProblem.Conflict, index, filePath);

				used[filePath] = change is StudioReplaceText;
			}
		}

		return null;
	}

	private StudioScriptEditReport? PlanCreate(StudioCreateScript create, int index)
	{
		string path = files.FindScript(create.Path)!;

		if (files.CheckCreate(path) is not ScriptFileProblem.None and var problem)
			return Report(ToProblem(problem), index, path);

		TextFileFormat format = documents.OpenOptionsFor(path).NewFileFormat;
		string text = WithLineEnds(format.LineTerminatorStyle, create.Text);

		if (CheckText(text, null, format.Encoding, index, path) is { } refusal)
			return refusal;

		var uri = DocumentUri.FromLocalPath(path);

		_changes.Add(new CreateFile(uri));

		if (text.Length > 0)
			_changes.Add(new TextDocumentEdit(uri, [new TextEdit(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0)), text)]));

		_texts[path] = text;
		_movedFiles.Add(path);

		return null;
	}

	private StudioScriptEditReport? PlanRename(StudioRenameScript rename, int index)
	{
		string path = files.FindScript(rename.Path)!;
		string newPath = files.FindScript(rename.NewPath)!;

		if (files.CheckRename(path, newPath) is not ScriptFileProblem.None and var problem)
			return Report(ToProblem(problem), index, problem == ScriptFileProblem.Taken ? newPath : path);

		_changes.Add(new RenameFile(DocumentUri.FromLocalPath(path), DocumentUri.FromLocalPath(newPath)));
		_movedFiles.Add(path);
		_movedFiles.Add(newPath);

		return null;
	}

	private async Task<StudioScriptEditReport?> PlanTextAsync(string path, int[] changes, List<WorkspaceChange> texts, CancellationToken cancellationToken)
	{
		if (files.CheckChange(path) is not ScriptFileProblem.None and var problem)
			return Report(ToProblem(problem), changes[0], path);

		if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
			return Report(StudioScriptEditProblem.ReadOnly, changes[0], path);

		if (await HoldAsync(path, cancellationToken).ConfigureAwait(true) is not { } snapshot)
			return Report(StudioScriptEditProblem.Unreadable, changes[0], path);

		string text = snapshot.Content;
		long revision = TextRevision.Of(text);

		foreach (int index in changes)
		{
			if ((edit.Changes[index] is StudioReplaceText replace ? replace.ExpectedRevision : ((StudioSetText)edit.Changes[index]).ExpectedRevision) is { } expected && expected != revision)
				return Report(StudioScriptEditProblem.Changed, index, path);
		}

		LineTerminatorStyle lineEnds = LineTerminatorDetector.Detect(text);

		if (lineEnds == LineTerminatorStyle.None)
			lineEnds = documents.OpenOptionsFor(path).NewFileFormat.LineTerminatorStyle;

		var source = new StringTextSnapshot(text);
		List<Part> parts = [];

		foreach (int index in changes)
		{
			if (edit.Changes[index] is StudioSetText set)
			{
				parts.Add(FindDifference(text, WithLineEnds(lineEnds, set.Text), index));
			}
			else if (edit.Changes[index] is StudioReplaceText replace)
			{
				if (FindOffset(source, replace.Range.Start) is not { } start || FindOffset(source, replace.Range.End) is not { } end || end < start)
					return Report(StudioScriptEditProblem.NoSuchPlace, index, path);

				parts.Add(new Part(start, end, WithLineEnds(lineEnds, replace.Text), index));
			}
		}

		// Texts that are put in at one place keep the order of the edit.
		parts = [.. parts.OrderBy(static part => part.Start)];

		var changed = new StringBuilder();
		int from = 0;

		foreach (Part part in parts)
		{
			if (part.Start < from)
				return Report(StudioScriptEditProblem.Conflict, part.Change, path);

			changed.Append(text, from, part.Start - from).Append(part.Text);
			from = part.End;
		}

		string newText = changed.Append(text, from, text.Length - from).ToString();

		if (newText == text)
			return null;

		bool isSaved = !documents.IsModified(snapshot.DocumentUri);

		if (isSaved && FindWriteFailure(path) is { } failure)
			return Report(StudioScriptEditProblem.Failed, changes[0], path) with { Detail = failure };

		if (CheckText(newText, text, snapshot.FileFormat.Encoding, changes[0], path) is { } refusal)
			return refusal;

		texts.Add(new TextDocumentEdit(
			snapshot.DocumentUri,
			[.. parts.Select(part => new TextEdit(new TextPositionRange(SnapshotEdits.GetPosition(source, part.Start), SnapshotEdits.GetPosition(source, part.End)), part.Text))])
		{
			// The user can type while the other files are checked.
			Version = snapshot.Version
		});

		_texts[path] = newText;

		if (isSaved)
			_savedFiles[path] = new SavedScript(text, File.GetLastWriteTimeUtc(path));

		return null;
	}

	// Another program can have the file in use, which is better known before the first file is changed.
	private static string? FindWriteFailure(string path)
	{
		try
		{
			using var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);

			return null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return exception.Message;
		}
	}

	private async Task<DocumentSnapshot?> HoldAsync(string path, CancellationToken cancellationToken)
	{
		var uri = DocumentUri.FromLocalPath(path);

		if (documents.Store.TryGetSnapshot(uri, out _))
			return await files.ReadOpenAsync(uri, cancellationToken).ConfigureAwait(true);

		DocumentViewCoordinatorOpenResult opened = await documents.Coordinator.OpenAsync(path, documents.OpenOptionsFor(path), cancellationToken).ConfigureAwait(true);

		cancellationToken.ThrowIfCancellationRequested();

		if (opened.Outcome == DocumentViewCoordinatorOpenOutcome.Opened)
			_openedFiles.Add(path);

		return opened.Snapshot;
	}

	// A character that the text of the user has already is no matter of the edit: the studio asks the user about it at the next save.
	private StudioScriptEditReport? CheckText(string text, string? before, TextEncoding encoding, int index, string path)
	{
		if (text.Length > ScriptFileRules.MaxCharacters)
			return Report(StudioScriptEditProblem.TooLong, index, path);

		if (DocumentFormats.FindUnencodable(text, encoding) is not { } character || (before is not null && DocumentFormats.FindUnencodable(before, encoding) is not null))
			return null;

		return Report(StudioScriptEditProblem.Character, index, path) with { Detail = character.Text };
	}

	private StudioScriptEditReport Report(StudioScriptEditProblem problem, int index, string path)
		=> new(problem) { Change = index, Path = files.Relative(path) };

	private static StudioScriptEditProblem ToProblem(ScriptFileProblem problem) => problem switch
	{
		ScriptFileProblem.Missing => StudioScriptEditProblem.Missing,
		ScriptFileProblem.Taken => StudioScriptEditProblem.Taken,
		ScriptFileProblem.Library => StudioScriptEditProblem.ReadOnly,
		ScriptFileProblem.RequiredByEngine => StudioScriptEditProblem.RequiredByEngine,
		ScriptFileProblem.Unsaved => StudioScriptEditProblem.Unsaved,
		_ => StudioScriptEditProblem.NoScript
	};

	private static string WithLineEnds(LineTerminatorStyle style, string text) => style switch
	{
		LineTerminatorStyle.CrLf => LineTerminatorNormalizer.NormalizeToLineFeeds(text).Replace("\n", "\r\n", StringComparison.Ordinal),
		LineTerminatorStyle.Lf => LineTerminatorNormalizer.NormalizeToLineFeeds(text),
		_ => text
	};

	private static int? FindOffset(StringTextSnapshot text, TextPosition position)
	{
		if (position.Line < 0 || position.Line >= text.LineCount || position.Character < 0)
			return null;

		ITextLine line = text.GetLineByNumber(position.Line + 1);

		return position.Character > line.Length ? null : line.Offset + position.Character;
	}

	// Only the part between the first and the last difference is replaced, so the carets and bookmarks around it stay where they are.
	private static Part FindDifference(string before, string after, int change)
	{
		int shorter = Math.Min(before.Length, after.Length);
		int start = 0;

		while (start < shorter && before[start] == after[start])
			start++;

		int end = 0;

		while (end < shorter - start && before[^(end + 1)] == after[^(end + 1)])
			end++;

		// A line end and a pair of surrogates are not taken apart.
		while (start > 0 && (IsInside(before, start) || IsInside(after, start)))
			start--;

		while (end > 0 && (IsInside(before, before.Length - end) || IsInside(after, after.Length - end)))
			end--;

		return new Part(start, before.Length - end, after[start..^end], change);

		static bool IsInside(string text, int offset)
			=> offset > 0 && offset < text.Length && ((text[offset - 1] == '\r' && text[offset] == '\n') || char.IsSurrogatePair(text[offset - 1], text[offset]));
	}

	private sealed record Part(int Start, int End, string Text, int Change);
}
