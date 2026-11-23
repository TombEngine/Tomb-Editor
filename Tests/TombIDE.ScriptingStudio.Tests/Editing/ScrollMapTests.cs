using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Windows;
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
	public void EveryEditor_HasTheStrip_AndTheMinimapIsOffByDefault() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		ScriptEditorView view = documents.ActiveView!;

		Assert.AreEqual(Visibility.Visible, view.Overview.Visibility);
		Assert.IsFalse(view.Overview.IsMinimapShown);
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
	public void TheDefaultsOfTheSettings_AreTheDefaultsOfTheEditorHost()
	{
		Assert.IsTrue(EditorSettings.OverviewRuler.Default);
		Assert.IsFalse(EditorSettings.Minimap.Default);
	}
}
