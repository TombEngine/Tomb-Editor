using Nickelony.Toolkit.FileOperations;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Modal;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The questions of the File Explorer: delete, a file the engine needs, and a name that is taken.
/// </summary>
/// <remarks>
/// Every question is awaited and answers the safe way when it is closed: nothing is deleted, renamed or replaced.
/// </remarks>
internal sealed class ExplorerPrompts(IMessageBoxService messages, ILocalizationService localization)
{
	private enum ConflictChoice
	{
		Replace,
		KeepBoth,
		Cancel
	}

	/// <summary>
	/// Asks whether to move files and folders to the recycle bin.
	/// </summary>
	/// <param name="paths">The items to delete.</param>
	/// <param name="requiredNames">The names of the files among them that the engine needs.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when the user agreed; <see langword="false"/> otherwise, and then nothing is deleted.</returns>
	public async Task<bool> ConfirmDeleteAsync(IReadOnlyList<string> paths, IReadOnlyList<string> requiredNames, CancellationToken cancellationToken)
	{
		string text = localization.Format("~TombIDE.Explorer.DeletePrompt", Name(paths));

		if (requiredNames.Count > 0)
			text += "\n\n" + localization.Format("~TombIDE.Explorer.RequiredPrompt", string.Join(", ", requiredNames));

		// A delete that breaks the build defaults to No.
		bool careful = requiredNames.Count > 0;

		MessageBoxOutcome answer = await messages
			.ShowAsync(
				text,
				localization["~TombIDE.Explorer.DeleteCaption"],
				MessageBoxButtons.YesNo,
				careful ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
				careful ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1,
				cancellationToken)
			.ConfigureAwait(true);

		return answer == MessageBoxOutcome.Yes;
	}

	/// <summary>
	/// Tells the user that items are not deleted, because their drive has no recycle bin and nothing is deleted for good.
	/// </summary>
	/// <param name="paths">The items.</param>
	/// <param name="cancellationToken">A token that cancels the message.</param>
	/// <returns>A task that completes when the message was closed.</returns>
	public Task ShowNoRecycleBinAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken)
		=> ShowFailureAsync(localization.Format("~TombIDE.Explorer.DeleteNoRecycleBin", Name(paths)), cancellationToken);

	private string Name(IReadOnlyList<string> paths)
		=> paths.Count == 1 ? Path.GetFileName(paths[0]) : localization.Format("~TombIDE.Explorer.ItemCount", paths.Count);

	/// <summary>
	/// Asks whether to rename or move files that the engine needs.
	/// </summary>
	/// <param name="requiredNames">The names of the files.</param>
	/// <param name="isMove"><see langword="true"/> for a move, <see langword="false"/> for a rename.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when the user agreed.</returns>
	public async Task<bool> ConfirmRequiredChangeAsync(IReadOnlyList<string> requiredNames, bool isMove, CancellationToken cancellationToken)
	{
		string text = localization.Format(isMove ? "~TombIDE.Explorer.MoveRequiredPrompt" : "~TombIDE.Explorer.RenameRequiredPrompt", string.Join(", ", requiredNames));

		MessageBoxOutcome answer = await messages
			.ShowAsync(
				text,
				localization["~TombIDE.Explorer.RequiredCaption"],
				MessageBoxButtons.YesNo,
				MessageBoxIcon.Warning,
				MessageBoxDefaultButton.Button2,
				cancellationToken)
			.ConfigureAwait(true);

		return answer == MessageBoxOutcome.Yes;
	}

	/// <summary>
	/// Tells the user that an operation did not complete.
	/// </summary>
	/// <param name="message">The reason.</param>
	/// <param name="cancellationToken">A token that cancels the message.</param>
	/// <returns>A task that completes when the message was closed.</returns>
	public async Task ShowFailureAsync(string message, CancellationToken cancellationToken)
		=> _ = await messages.ShowAsync(message, localization["~TombIDE.Explorer.ErrorCaption"], MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, cancellationToken).ConfigureAwait(true);

	/// <summary>
	/// Asks what to do with the items of a move or a copy whose names are taken in the target folder; asked once for all of them.
	/// </summary>
	/// <param name="conflicts">The items that land on existing ones.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns>The policy for every conflict; <see cref="FileConflictPolicy.Cancel"/> when the question was closed.</returns>
	public async Task<FileConflictPolicy> AskConflictAsync(IReadOnlyList<FileConflict> conflicts, CancellationToken cancellationToken)
	{
		string first = Path.GetFileName(conflicts[0].DestinationPath);
		string text = conflicts.Count == 1
			? localization.Format("~TombIDE.Explorer.ConflictPrompt", first)
			: localization.Format("~TombIDE.Explorer.ConflictManyPrompt", first, conflicts.Count - 1);

		ConflictChoice choice = await messages
			.ShowAsync(
				text,
				localization["~TombIDE.Explorer.ConflictCaption"],
				MessageBoxIcon.Question,
				[
					new MessageBoxButton<ConflictChoice>(localization["~TombIDE.Explorer.KeepBoth"], ConflictChoice.KeepBoth, ModalButtonRoles.Default),
					new MessageBoxButton<ConflictChoice>(localization["~TombIDE.Explorer.Replace"], ConflictChoice.Replace),
					new MessageBoxButton<ConflictChoice>(localization["~TombIDE.Explorer.CancelButton"], ConflictChoice.Cancel, ModalButtonRoles.Cancel)
				],
				cancellationToken)
			.ConfigureAwait(true);

		return choice switch
		{
			ConflictChoice.KeepBoth => FileConflictPolicy.KeepBoth,
			ConflictChoice.Replace => FileConflictPolicy.Overwrite,
			_ => FileConflictPolicy.Cancel
		};
	}
}

/// <summary>
/// Settles the name conflicts of a move or a copy of the File Explorer with one question (<see cref="ExplorerPrompts.AskConflictAsync"/>).
/// </summary>
internal sealed class ExplorerConflictResolver(ExplorerPrompts prompts) : IFileConflictResolver
{
	/// <inheritdoc/>
	public async Task<IReadOnlyList<FileConflictPolicy>> ResolveAsync(IReadOnlyList<FileConflict> conflicts, CancellationToken cancellationToken)
	{
		FileConflictPolicy policy = await prompts.AskConflictAsync(conflicts, cancellationToken).ConfigureAwait(true);

		return [.. conflicts.Select(_ => policy)];
	}
}
