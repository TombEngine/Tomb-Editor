#nullable enable

using Nickelony.IDEKit.Core.Editing;
using Nickelony.IDEKit.Workspace.Replacement;

namespace TombIDE.ScriptingStudio.TextEditing;

internal enum TextWorkspaceCommandStatus
{
	Applied,
	NoChanges,
	Cancelled,
	ValidationFailed,
	PartiallyApplied
}

internal readonly record struct TextWorkspaceCommandResult(
	TextWorkspaceCommandStatus Status,
	DocumentReplacementResult? ApplicationResult)
{
	public DocumentReplacementChangeSet? ChangeSet => ApplicationResult?.ChangeSet;

	public static TextWorkspaceCommandResult NoChanges { get; } = new(TextWorkspaceCommandStatus.NoChanges, null);

	public static TextWorkspaceCommandResult Cancelled { get; } = new(TextWorkspaceCommandStatus.Cancelled, null);

	public static TextWorkspaceCommandResult Applied(DocumentReplacementResult result)
		=> new(TextWorkspaceCommandStatus.Applied, result);

	public static TextWorkspaceCommandResult ValidationFailed(DocumentReplacementResult result)
		=> new(TextWorkspaceCommandStatus.ValidationFailed, result);

	public static TextWorkspaceCommandResult PartiallyApplied(DocumentReplacementResult result)
		=> new(TextWorkspaceCommandStatus.PartiallyApplied, result);
}
