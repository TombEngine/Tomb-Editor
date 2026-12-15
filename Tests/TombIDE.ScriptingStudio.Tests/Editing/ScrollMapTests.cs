using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Overview;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Editing;

/// <summary>
/// The code scroll map in the studio (owner feedback 2, Q4): every editor has the strip, and the settings of the Options window show and hide it and the minimap in the
/// editors that are open.
/// </summary>
[TestClass]
public class ScrollMapTests
{
	[TestMethod]
	public void EveryEditor_HasTheStrip_AndTheMinimapIsOnByDefault() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		ScriptEditorView view = documents.ActiveView!;

		Assert.AreEqual(Visibility.Visible, view.Overview.Visibility);
		Assert.IsTrue(view.Overview.IsMinimapShown);
		Assert.IsTrue(EditorSettings.All.Contains(EditorSettings.OverviewRuler));
		Assert.IsTrue(EditorSettings.All.Contains(EditorSettings.Minimap));
	});

	[TestMethod]
	public void TheSettings_ShowAndHideTheStripAndTheMinimap_InTheOpenEditors() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		ScriptEditorView view = documents.ActiveView!;

		Assert.IsTrue(view.Overview.IsMinimapShown, "The minimap is on by default.");

		_ = await settings.SetValueAsync(EditorSettings.Minimap, false);
		await WpfTestHost.WaitUntilAsync(() => !view.Overview.IsMinimapShown, "the minimap to go");

		_ = await settings.SetValueAsync(EditorSettings.Minimap, true);
		await WpfTestHost.WaitUntilAsync(() => view.Overview.IsMinimapShown, "the minimap to show");

		_ = await settings.SetValueAsync(EditorSettings.OverviewRuler, false);
		await WpfTestHost.WaitUntilAsync(() => view.Overview.Visibility == Visibility.Collapsed, "the strip to hide");

		Assert.IsFalse(view.Overview.IsMinimapShown, "The minimap needs the strip.");

		_ = await settings.SetValueAsync(EditorSettings.OverviewRuler, true);
		await WpfTestHost.WaitUntilAsync(() => view.Overview.Visibility == Visibility.Visible, "the strip to show");

		Assert.IsTrue(view.Overview.IsMinimapShown);
	});

	[TestMethod]
	public void TheScrollMapIsTheOnlyVerticalBar_WithAndWithoutTheMinimap_RenderedOnDarkAndLight() => WpfTestHost.RunAsync(async () =>
	{
		try
		{
			foreach (Theme palette in new[] { Theme.Dark, Theme.Light })
			{
				ThemeManager.Apply(palette);

				await using StudioHarness studio = await StudioHarness.StartAsync();

				var documents = studio.Services.GetRequiredService<DocumentSession>();
				var settings = studio.Services.GetRequiredService<ISettings>();
				string path = Path.Combine(studio.Root, "Long.txt");

				await File.WriteAllLinesAsync(path, Enumerable.Range(0, 300).Select(static i => "line " + i + " of a document that is longer than the view"));
				_ = await documents.OpenAsync(path);

				ScriptEditorView view = documents.ActiveView!;

				WpfTestHost.Flush();
				studio.View.UpdateLayout();

				Assert.AreEqual(ScrollBarVisibility.Hidden, view.Editor.VerticalScrollBarVisibility, $"{palette}: the editor has no bar of its own while the scroll map is shown.");
				Assert.IsTrue(view.Overview.IsMinimapShown);

				_ = studio.Render("scroll-map-with-minimap", palette);

				_ = await settings.SetValueAsync(EditorSettings.Minimap, false);
				await WpfTestHost.WaitUntilAsync(() => !view.Overview.IsMinimapShown, "the minimap to go");

				Assert.AreEqual(ScrollBarVisibility.Hidden, view.Editor.VerticalScrollBarVisibility, $"{palette}: the scroll map alone is the bar.");

				_ = studio.Render("scroll-map-without-minimap", palette);
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

	[TestMethod]
	public void TheMinimapSettings_ReachTheOpenEditors_AndDefaultToWhatTheEditorHostHas() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		ScriptEditorView view = documents.ActiveView!;

		Assert.AreEqual(ScriptEditorSettings.Default.MinimapOptions, view.Overview.MinimapOptions, "The defaults are the options of the host: always shown, blocks, proportional.");
		Assert.AreEqual(MinimapVisibilityMode.Always, view.Overview.MinimapOptions.Visibility);

		_ = await settings.SetValueAsync(EditorSettings.MinimapRenderCharacters, true);
		_ = await settings.SetValueAsync(EditorSettings.MinimapSize, "fill");
		_ = await settings.SetValueAsync(EditorSettings.MinimapSlider, "mouseOver");
		_ = await settings.SetValueAsync(EditorSettings.MinimapScale, 2.0);
		_ = await settings.SetValueAsync(EditorSettings.MinimapHideWhenNarrow, true);

		await WpfTestHost.WaitUntilAsync(() => view.Overview.MinimapOptions.Scale == 2 && view.Overview.MinimapOptions.Visibility == MinimapVisibilityMode.Automatic, "the minimap options to arrive");

		MinimapOptions options = view.Overview.MinimapOptions;

		Assert.IsTrue(options.RenderCharacters);
		Assert.AreEqual(MinimapSizeMode.Fill, options.Size);
		Assert.AreEqual(MinimapSliderVisibilityMode.MouseOver, options.SliderVisibility);
	});

	[TestMethod]
	public void TheMinimapSizeAndSlider_RefuseAValueThatIsNoEntryOfTheirList()
	{
		Assert.IsNull(EditorSettings.MinimapSize.ValidateValue("fit"));
		Assert.IsNotNull(EditorSettings.MinimapSize.ValidateValue("huge"));
		Assert.IsNull(EditorSettings.MinimapSlider.ValidateValue("mouseOver"));
		Assert.IsNotNull(EditorSettings.MinimapSlider.ValidateValue("never"));
		Assert.IsNotNull(EditorSettings.MinimapScale.ValidateValue(4.0));
	}

	[TestMethod]
	public void TheDefaultsOfTheSettings_AreTheDefaultsOfTheEditorHost()
	{
		Assert.IsTrue(EditorSettings.OverviewRuler.Default);
		Assert.IsTrue(EditorSettings.Minimap.Default);
		Assert.IsTrue(ScriptEditorSettings.Default.Minimap);
	}
}
