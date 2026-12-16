using Nickelony.Toolkit.QuickPick;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.Palette;

/// <summary>
/// The row that a palette item stands for.
/// </summary>
/// <param name="Category">The category.</param>
/// <param name="Row">The row.</param>
internal sealed record CatalogPick(CatalogCategory Category, CatalogRowItem Row);

/// <summary>
/// The Script Catalog mode of the palette (<c>%</c>): every row of every category, listed by its identity with the category and the value that Ctrl+C copies; picking one
/// shows its description in the reference split.
/// </summary>
internal sealed class ScriptCatalogQuickPickProvider(ScriptCatalogViewModel catalog, ReferenceDescriptionService descriptions, ILocalizationService localization) : IQuickPickProvider
{
	/// <inheritdoc/>
	public string Prefix => "%";

	/// <inheritdoc/>
	public string Name => localization["~TombIDE.Palette.Catalog.Name"];

	/// <inheritdoc/>
	public string Placeholder => localization["~TombIDE.Palette.Catalog.Placeholder"];

	/// <inheritdoc/>
	public QuickPickFilterMode FilterMode => QuickPickFilterMode.Fuzzy;

	/// <inheritdoc/>
	public string EmptyText => localization["~TombIDE.Palette.Catalog.Empty"];

	/// <inheritdoc/>
	public async Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken)
	{
		if (!catalog.IsLoaded)
			await catalog.LoadAsync(cancellationToken).ConfigureAwait(true);

		var items = new List<QuickPickItem>();

		foreach (CatalogCategory category in catalog.Categories)
		{
			string copy = category.Catalog.Columns.Count > category.DefaultCopyIndex ? category.Catalog.Columns[category.DefaultCopyIndex].Id : string.Empty;

			for (int i = 0; i < category.Rows.Count; i++)
			{
				CatalogRowItem row = category.Rows[i];

				items.Add(new QuickPickItem(category.Catalog.Id + "/" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), row.Identity)
				{
					Description = category.Catalog.Title,
					TrailingText = copy.Length > 0 && category.DefaultCopyIndex != category.IdentityIndex ? row.Values[category.DefaultCopyIndex] : null,
					Tag = new CatalogPick(category, row)
				});
			}
		}

		return items;
	}

	/// <inheritdoc/>
	public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken)
	{
		if (request.Item.Tag is CatalogPick pick)
			_ = descriptions.OpenEntry(pick.Category, pick.Row);

		return Task.CompletedTask;
	}
}
