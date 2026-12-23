using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Windows;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Catalogs;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The Script Catalog core: the categories of the engine profile, the search over every column, and the grid
/// columns.
/// </summary>
[TestClass]
public class ScriptCatalogTests
{
	private static Task<StudioHarness> StartTrngAsync()
		=> StudioHarness.StartAsync(
			seed: static studio => _ = Directory.CreateDirectory(Path.Combine(studio.Root, "Engine")),
			configure: static services => services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua)));

	[TestMethod]
	public void EveryCategoryOfTheTrngReference_LoadsWithRowsAndAHeader() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartTrngAsync();

		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();

		await catalog.LoadAsync();

		Assert.IsTrue(catalog.Categories.Count >= 8, "The TRNG reference has the commands, the mnemonics, the slots and more: " + catalog.Categories.Count);
		Assert.IsNotNull(catalog.SelectedCategory, "The first category is selected.");

		foreach (CatalogCategory category in catalog.Categories)
		{
			Assert.IsTrue(category.Rows.Count > 0, category.Catalog.Title + " has no rows.");
			Assert.IsFalse(string.IsNullOrWhiteSpace(category.Catalog.Title));
			StringAssert.Contains(category.Display, "(" + category.Rows.Count + ")");
		}
	});

	[TestMethod]
	public void NoLongTextColumn_IsEverAGridColumn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartTrngAsync();

		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();

		await catalog.LoadAsync();

		foreach (CatalogCategory category in catalog.Categories)
			Assert.IsFalse(category.GridColumns.Any(static column => column.Kind == ScriptCatalogColumnKind.LongText), category.Catalog.Title);
	});

	[TestMethod]
	public void TheSearch_MatchesAnyColumn_IncludingBracketsAndQuotes_WithoutAnExpression() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartTrngAsync();

		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();

		await catalog.LoadAsync();

		CatalogCategory category = catalog.Categories.First();

		// Any value of a row, in another case, finds its row.
		string value = category.Rows[category.Rows.Count / 2].Values.First(static text => text.Length > 2);

		catalog.SearchText = value.ToUpperInvariant();
		catalog.ApplySearch();

		Assert.IsTrue(catalog.Rows.Count >= 1);
		Assert.IsTrue(catalog.Rows.All(row => row.SearchKey.Contains(value.ToLowerInvariant(), StringComparison.Ordinal)));
		StringAssert.Contains(catalog.Footer, "of " + category.Rows.Count);

		// The characters that broke the filter expression of the old grid are plain text here.
		foreach (string special in new[] { "[", "]", "[abc", "'", "\"", "*", "%"})
		{
			catalog.SearchText = special;
			catalog.ApplySearch();

			Assert.IsTrue(catalog.Rows.All(row => row.SearchKey.Contains(special, StringComparison.Ordinal)), special);
		}

		catalog.SearchText = "zzz-no-such-entry";
		catalog.ApplySearch();

		Assert.AreEqual(0, catalog.Rows.Count);
	});

	[TestMethod]
	public void TheSelectedRow_IsSelectedAgain_WhenTheSearchShowsIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartTrngAsync();

		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();

		await catalog.LoadAsync();

		var window = new Window { Content = new ScriptCatalogView(catalog), Width = 420, Height = 240, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		try
		{
			window.Show();
			WpfTestHost.Flush();

			CatalogRowItem chosen = catalog.Rows[^1];

			catalog.SelectedRow = chosen;
			catalog.IsDescriptionOpen = true;

			int requests = 0;

			catalog.DescriptionRequested += (_, _) => requests++;

			catalog.SearchText = chosen.Identity;
			Assert.AreSame(chosen, catalog.SelectedRow, "The search shows the row.");

			catalog.SearchText = "zzz-no-such-entry";
			Assert.IsNull(catalog.SelectedRow, "The search hides the row.");

			catalog.SearchText = string.Empty;
			WpfTestHost.Flush();
			Assert.AreSame(chosen, catalog.SelectedRow);
			Assert.AreEqual(0, requests, "The description of the row is shown already.");
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void SwitchingTheCategory_KeepsTheSearchText_AndClearsTheSelectedRow() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartTrngAsync();

		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();

		await catalog.LoadAsync();

		catalog.SearchText = "a";
		catalog.ApplySearch();
		catalog.SelectedRow = catalog.Rows.First();

		catalog.MoveCategory(1);

		Assert.AreEqual("a", catalog.SearchText);
		Assert.IsNull(catalog.SelectedRow);
		Assert.AreSame(catalog.Categories[1], catalog.SelectedCategory);

		// Previous from the first wraps to the last.
		catalog.SelectedCategory = catalog.Categories[0];
		catalog.MoveCategory(-1);

		Assert.AreSame(catalog.Categories[^1], catalog.SelectedCategory);
	});

	[TestMethod]
	public void AnEngineWithoutACatalog_ShowsItsEmptyState() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(configure: static services => services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.TwoLuaBindings)));

		var catalog = studio.Services.GetRequiredService<ScriptCatalogViewModel>();

		await catalog.LoadAsync();

		Assert.AreEqual(0, catalog.Categories.Count);
		Assert.IsTrue(catalog.HasNoCatalog);
	});
}
