using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// One row of a result tree (plan T47g): a group, a file, an outline entry, a match.
/// </summary>
/// <param name="Key">The key of the row: unique in the tree and stable across a refresh, so the expansion and the selection survive it.</param>
/// <param name="Label">The text of the row.</param>
/// <param name="Children">The rows below this one.</param>
internal sealed record ResultNode(string Key, string Label, IReadOnlyList<ResultNode> Children)
{
	/// <summary>
	/// Gets the tooltip of the row.
	/// </summary>
	public string? Tooltip { get; init; }

	/// <summary>
	/// Gets the name that a screen reader says for the row (a match: the file, the line and the text), or <see langword="null"/> to say the label.
	/// </summary>
	public string? AccessibleName { get; init; }

	/// <summary>
	/// Gets the key of the icon of the row (the glyph hook of the tree list).
	/// </summary>
	public string? IconKey { get; init; }

	/// <summary>
	/// Gets the short badge at the end of the row, such as the number of matches of a file.
	/// </summary>
	public string? Badge { get; init; }

	/// <summary>
	/// Gets the text of a match row, with the part to mark; <see langword="null"/> for a row that is no match.
	/// </summary>
	public ResultMatchText? MatchText { get; init; }

	/// <summary>
	/// Gets what the row stands for: the target of a jump, a symbol.
	/// </summary>
	public object? Payload { get; init; }

	/// <summary>
	/// Creates a row with no children.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <param name="label">The text.</param>
	/// <returns>The row.</returns>
	public static ResultNode Leaf(string key, string label)
		=> new(key, label, []);
}
