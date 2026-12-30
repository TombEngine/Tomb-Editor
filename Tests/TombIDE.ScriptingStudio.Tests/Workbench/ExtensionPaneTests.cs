using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Docking;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The panes of extensions in the text of a layout, and what the presenter does with a pane that nobody offers, which is why <see cref="ExtensionPanes"/> exists.
/// </summary>
[TestClass]
public class ExtensionPaneTests
{
	private const string Id = "ext:test.a/notes";

	[TestMethod]
	public void ThePresenterDropsASavedPaneThatNobodyOffers_AndShowsOneThatTheTextLacks() => WpfTestHost.RunAsync(async () =>
	{
		string without, with;

		await using (StudioHarness studio = await StudioHarness.StartAsync())
		{
			StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;

			without = dock.Capture().Panels;
			_ = studio.Services.GetRequiredService<IStudioPaneRegistry>().Register(new StudioPaneDefinition(Id, "Notes", static () => new TextBox()) { Side = DockedPanelSide.Right });
			with = dock.Capture().Panels;
			dock.Presenter.RestorePanels(without);
			Assert.IsTrue(dock.Presenter.IsPanelVisible(Id));
		}

		await using (StudioHarness studio = await StudioHarness.StartAsync())
		{
			StudioDock dock = studio.Services.GetRequiredService<StudioLayoutService>().Dock!;

			Assert.IsNull(dock.LayoutPanes, "A studio without extensions restores and saves its layouts as they are.");
			dock.Presenter.RestorePanels(with);
			Assert.AreEqual(1, ExtensionPaneText.Read(with).Count);
			Assert.AreEqual(0, ExtensionPaneText.Read(dock.Capture().Panels).Count);
		}
	});

	[TestMethod]
	public void TheMarkIsAPartOfTheText_AndATextWithoutExtensionsStaysAsItIs()
	{
		const string Plain = "<LayoutRoot><LayoutAnchorable  Title=\"ext:\" ContentId=\"explorer\" /></LayoutRoot>";
		const string Text = "<LayoutRoot><Hidden><LayoutAnchorable Title=\"Notes\" ContentId=\"ext:test.a/notes#waiting\" /><LayoutAnchorable ContentId=\"ext:test.a/tips\" /></Hidden></LayoutRoot>";

		Assert.AreSame(Plain, ExtensionPaneText.ChangeIds(Plain, static id => id + "x"));
		Assert.AreEqual(0, ExtensionPaneText.Read(Plain).Count);

		ExtensionPaneName[] panes = [.. ExtensionPaneText.Read(Text)];

		Assert.AreEqual("ext:test.a/notes True Notes, ext:test.a/tips False ", string.Join(", ", panes.Select(static pane => $"{pane.Id} {pane.IsWaiting} {pane.Title}")));
		Assert.IsFalse(ExtensionPaneText.Read(ExtensionPaneText.ChangeIds(Text, TombLib.Workbench.Wpf.Extensions.Panels.ExtensionPanelEntry.RemoveMark)).Any(static pane => pane.IsWaiting));

		const string Broken = "<LayoutRoot \"ext:\"";

		Assert.AreSame(Broken, ExtensionPaneText.ChangeIds(Broken, static id => id + "x"));
	}
}
