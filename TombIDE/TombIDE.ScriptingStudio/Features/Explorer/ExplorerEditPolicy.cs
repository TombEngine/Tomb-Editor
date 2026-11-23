using Nickelony.Toolkit.DragAndDrop;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.TreeList.Files;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The edit, drag and drop policy of the File Explorer: the policy of the library for files, with one question added before a file the engine needs is
/// renamed (plan T33).
/// </summary>
/// <remarks>
/// A move by drag and drop asks through <c>FileTreePolicy.ConfirmMove</c> (set by the view model), and a delete asks in
/// <see cref="ExplorerFileOperations.DeleteAsync"/>; the rename is the one operation the library policy commits itself, so the question is asked here, after the name
/// was typed. A refused question leaves the edit box open with the reason.
/// </remarks>
internal sealed class ExplorerEditPolicy(FileTreePolicy inner, ExplorerFileOperations operations) : ITreeListEditPolicy<FileTreeItem, string>, IDropPolicy, IDragSourcePolicy
{
	/// <inheritdoc/>
	public string SourceKind => inner.SourceKind;

	/// <inheritdoc/>
	public bool CanRename(FileTreeItem item)
		=> inner.CanRename(item);

	/// <inheritdoc/>
	public TreeListEditIssue? Validate(TreeListEditRequest<FileTreeItem, string> request)
		=> inner.Validate(request);

	/// <inheritdoc/>
	public async Task<TreeListEditResult> CommitAsync(TreeListEditRequest<FileTreeItem, string> request, CancellationToken cancellationToken)
	{
		if (request.Kind == TreeListEditKind.Rename && request.Item is { } item && request.Text != item.Name && !await operations.ConfirmRenameAsync(item.FilePath, cancellationToken).ConfigureAwait(true))
			return TreeListEditResult.Rejected(new TreeListEditIssue(TreeListEditSeverity.Warning, operations.Messages.OperationCanceled));

		return await inner.CommitAsync(request, cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public IReadOnlyList<object> GetItems(DragSourceRequest request)
		=> inner.GetItems(request);

	/// <inheritdoc/>
	public TransferEffects GetAllowedEffects(IReadOnlyList<object> items)
		=> inner.GetAllowedEffects(items);

	/// <inheritdoc/>
	public string? GetDragLabel(IReadOnlyList<object> items)
		=> inner.GetDragLabel(items);

	/// <inheritdoc/>
	public IReadOnlyList<string> GetFilePaths(IReadOnlyList<object> items)
		=> inner.GetFilePaths(items);

	/// <inheritdoc/>
	public void HandleDragCompleted(DragSession session, TransferResult result)
		=> inner.HandleDragCompleted(session, result);

	/// <inheritdoc/>
	public DropDecision Decide(DropRequest request)
		=> inner.Decide(request);

	/// <inheritdoc/>
	public Task<TransferResult> DropAsync(DropRequest request, DropDecision decision, CancellationToken cancellationToken)
		=> inner.DropAsync(request, decision, cancellationToken);
}
