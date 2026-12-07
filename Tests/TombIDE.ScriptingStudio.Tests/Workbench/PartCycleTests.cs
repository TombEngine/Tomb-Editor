using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// F6 and Shift+F6 (phase 10 part C, owner-delegated): the focus cycles through the active editor, the side panes, the bottom panes and the status bar, and back, as Visual Studio Code
/// does with Focus Next Part. The docking library has no such command.
/// </summary>
[TestClass]
public class PartCycleTests
{
	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	[TestMethod]
	public void TheParts_AreTheEditorThenTheSidePanesThenTheBottomPanes_AndTheStatusBarWhileItIsShown() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WpfTestHost.Flush();

		var parts = studio.Services.GetRequiredService<StudioParts>();
		IReadOnlyList<StudioPart> list = parts.GetParts();

		Assert.AreEqual(StudioPartKind.Editor, list[0].Kind, "The cycle starts at the editor.");
		CollectionAssert.AreEqual(list.OrderBy(static part => part.Kind).Select(static part => part.Id).ToArray(), list.Select(static part => part.Id).ToArray(), "Editor, side panes, bottom panes, status bar.");
		Assert.IsTrue(list.Any(static part => part.Kind == StudioPartKind.Side), "A pane beside the editor.");
		Assert.IsTrue(list.Any(static part => part is { Kind: StudioPartKind.Bottom, Id: StudioPaneIds.Problems }), "The Problems under the editor.");
		Assert.AreEqual(list.Count, list.Select(static part => part.Id).Distinct().Count());

		Assert.AreEqual(StudioPartKind.StatusBar, list[^1].Kind, "The status bar holds buttons (the counts, the position, the encoding), so it is the last stop.");

		// A pane that is hidden is not a part, and the status bar goes with its toggle.
		studio.Services.GetRequiredService<StudioLayoutService>().Dock!.Presenter.HidePanel(StudioPaneIds.Problems);
		WpfTestHost.Flush();

		Assert.IsFalse(parts.GetParts().Any(static part => part.Id == StudioPaneIds.Problems));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewStatusBar));
		await WpfTestHost.WaitUntilAsync(() => !parts.GetParts().Any(static part => part.Kind == StudioPartKind.StatusBar), "the status bar is no part while it is hidden");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewStatusBar));
		await WpfTestHost.WaitUntilAsync(() => parts.GetParts().Any(static part => part.Kind == StudioPartKind.StatusBar), "and it is a part again when it is shown");
	});

	[TestMethod]
	public void F6_MovesTheFocusToTheNextPartAndBackToTheEditor_AndShiftF6GoesTheOtherWay() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WpfTestHost.Flush();

		var parts = studio.Services.GetRequiredService<StudioParts>();
		IReadOnlyList<StudioPart> list = parts.GetParts();

		Assert.IsTrue(list.Count >= 3, "The editor, a side pane and a bottom pane at least: " + string.Join(", ", list.Select(static part => part.Id)));

		list[0].Focus();
		WpfTestHost.Flush();

		Assert.AreEqual(0, StudioParts.IndexOfFocus(parts.GetParts()), "The focus starts in the editor.");

		for (int i = 1; i <= list.Count; i++)
		{
			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewFocusNextPart));
			WpfTestHost.Flush();

			Assert.AreEqual(i % list.Count, StudioParts.IndexOfFocus(parts.GetParts()), $"F6 number {i} goes to {list[i % list.Count].Id}.");
		}

		// Back from the editor goes to the last part, and on to the one before it.
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewFocusPreviousPart));
		WpfTestHost.Flush();

		Assert.AreEqual(list.Count - 1, StudioParts.IndexOfFocus(parts.GetParts()));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewFocusPreviousPart));
		WpfTestHost.Flush();

		Assert.AreEqual(list.Count - 2, StudioParts.IndexOfFocus(parts.GetParts()));
	});

	[TestMethod]
	public void FromAPlaceThatIsInNoPart_F6GoesToTheFirstPart_AndShiftF6ToTheLast() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WpfTestHost.Flush();

		var parts = studio.Services.GetRequiredService<StudioParts>();
		int count = parts.GetParts().Count;

		// The menu bar is in no part.
		_ = studio.View.Menu.Focus();
		WpfTestHost.Flush();

		Assert.AreEqual(-1, StudioParts.IndexOfFocus(parts.GetParts()));
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewFocusNextPart));
		WpfTestHost.Flush();

		Assert.AreEqual(0, StudioParts.IndexOfFocus(parts.GetParts()));

		_ = studio.View.Menu.Focus();
		WpfTestHost.Flush();

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewFocusPreviousPart));
		WpfTestHost.Flush();

		Assert.AreEqual(count - 1, StudioParts.IndexOfFocus(parts.GetParts()));
	});

	[TestMethod]
	public void TheKeysOfTheCycle_AreF6AndShiftF6_AndTheCommandsAreInNoMenu() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WorkbenchKeyBindings keys = await studio.Services.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		Assert.AreEqual("F6", keys.GetDisplayText(StudioCommandIds.ViewFocusNextPart));
		Assert.AreEqual("Shift+F6", keys.GetDisplayText(StudioCommandIds.ViewFocusPreviousPart));

		WpfTestHost.Flush();

		// Visual Studio Code has them in no menu either (owner feedback O21): the keys and the palette reach them.
		string[] entries = [.. studio.View.Menu.Items.OfType<MenuItem>().SelectMany(static menu => MenuHeader.ShownDeep(menu)).Select(static item => MenuHeader.Of(item.Header))];

		CollectionAssert.DoesNotContain(entries, "Focus Next Part");
		CollectionAssert.DoesNotContain(entries, "Focus Previous Part");
		Assert.IsTrue(studio.Provider.GetRequiredService<CommandHost>().Catalog.Descriptors.Any(static descriptor => descriptor.Id == StudioCommandIds.ViewFocusNextPart), "The palette lists the command.");
	});
}
