using Nickelony.Toolkit.QuickPick;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Workbench.Palette;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The Tab Size mode of the palette (owner feedback 2): the widths of an indentation level, 1 to 8, for the active editor, which Change Tab Size opens. The size that the editor
/// has is marked and starts active; accepting a size keeps the style (spaces or tabs) and sets the size as a choice of the user.
/// </summary>
/// <param name="documents">The documents whose active editor the size is for.</param>
/// <param name="indentation">What accepting a size does.</param>
/// <param name="localization">The texts of the mode.</param>
internal sealed class TabSizeQuickPickProvider(DocumentSession documents, IndentationService indentation, ILocalizationService localization) : IQuickPickProvider
{
	/// <inheritdoc/>
	public string Prefix => PaletteModes.TabSize.Prefix;

	/// <inheritdoc/>
	public string Name => localization["~TombIDE.Palette.TabSize.Name"];

	/// <inheritdoc/>
	public string Placeholder => localization["~TombIDE.Palette.TabSize.Placeholder"];

	/// <inheritdoc/>
	public string EmptyText => localization["~TombIDE.Palette.TabSize.Empty"];

	/// <inheritdoc/>
	public string? InitialActiveKey => documents.ActiveView is { } view ? Key(view.Indentation.Size) : null;

	/// <inheritdoc/>
	public Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
	{
		if (documents.ActiveView is not { } view)
			return Task.FromResult<IReadOnlyList<QuickPickItem>>([]);

		IReadOnlyList<QuickPickItem> items =
		[
			.. IndentationMenu.Sizes.Select(size => new QuickPickItem(Key(size), size.ToString(CultureInfo.CurrentCulture))
			{
				Description = size == view.Indentation.Size ? localization["~TombIDE.Palette.TabSize.Current"] : null,
				Tag = size
			})
		];

		return Task.FromResult(items);
	}

	/// <inheritdoc/>
	public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
	{
		if (documents.ActiveView is { } view && request.Item.Tag is int size)
			indentation.Use(view, view.Indentation.InsertSpaces, size);

		return Task.CompletedTask;
	}

	private static string Key(int size)
		=> size.ToString(CultureInfo.InvariantCulture);
}
