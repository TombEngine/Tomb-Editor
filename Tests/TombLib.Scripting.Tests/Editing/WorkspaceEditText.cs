using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using System.Linq;

namespace TombLib.Scripting.Tests.Editing;

/// <summary>
/// Applies the text edits of a workspace edit to a string, so tests can compare the text a writer produces.
/// </summary>
internal static class WorkspaceEditText
{
	/// <summary>
	/// Applies every text edit of a single-document workspace edit.
	/// </summary>
	/// <param name="text">The text the edit was computed from.</param>
	/// <param name="edit">The workspace edit, or <see langword="null"/> for no change.</param>
	/// <returns>The edited text; <paramref name="text"/> when <paramref name="edit"/> is <see langword="null"/>.</returns>
	public static string Apply(string text, WorkspaceEdit? edit)
	{
		if (edit is null)
			return text;

		Assert.AreEqual(1, edit.DocumentEdits.Count, "A writer edits one document.");
		Assert.IsFalse(edit.HasResourceOperations);

		var snapshot = new StringTextSnapshot(text);
		var operations = edit.DocumentEdits[0].TextEdits
			.Select(textEdit => (Start: ToOffset(snapshot, textEdit.Range.Start), End: ToOffset(snapshot, textEdit.Range.End), textEdit.NewText))
			.OrderByDescending(operation => operation.Start)
			.ToList();

		foreach ((int start, int end, string newText) in operations)
			text = text[..start] + newText + text[end..];

		return text;
	}

	private static int ToOffset(ITextSnapshot snapshot, TextPosition position)
		=> snapshot.GetLineByNumber(position.Line + 1).Offset + position.Character;
}
