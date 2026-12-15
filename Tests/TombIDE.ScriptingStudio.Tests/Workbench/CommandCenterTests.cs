using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.KeyBindings;
using System.Windows.Controls.Primitives;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Palette;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The command center at the right end of the toolbar row (the toolbar line of the UI proposal, owner feedback 19): a box that opens the files palette as Ctrl+P does.
/// </summary>
[TestClass]
public class CommandCenterTests
{
	[TestMethod]
	public void AClick_OpensTheFilesPalette_ThroughItsCommand() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var palette = studio.Services.GetRequiredService<PaletteHost>();

		Assert.IsFalse(palette.IsOpen);
		Assert.IsNotNull(studio.View.CommandCenter, "The toolbar row has the box.");

		studio.View.CommandCenter.RaiseEvent(new System.Windows.RoutedEventArgs(ButtonBase.ClickEvent));
		WpfTestHost.Flush();

		Assert.IsTrue(palette.IsOpen, "The palette is open after the click.");
	});

	[TestMethod]
	public void TheBoxShowsThePlaceholder_TheKeyOfTheFilesPalette_AndATooltipWithBothKeys() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		var localization = studio.Services.GetRequiredService<ILocalizationService>();
		var box = studio.View.CommandCenter!;

		Assert.AreEqual(localization["~TombIDE.CommandCenter.Placeholder"], box.Placeholder);
		Assert.AreNotEqual("~TombIDE.CommandCenter.Placeholder", box.Placeholder, "The key is in the string table.");
		Assert.AreEqual(keys.GetDisplayText(PaletteModes.Files.CommandId), box.Hint);
		Assert.IsFalse(string.IsNullOrEmpty(box.Hint), "Ctrl+P is bound by default.");
		StringAssert.Contains((string)box.ToolTip, box.Hint);
		StringAssert.Contains((string)box.ToolTip, keys.GetDisplayText(PaletteModes.Commands.CommandId));
	});

	[TestMethod]
	public void ANarrowWindow_ShrinksTheBoxToItsIcon() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var box = studio.View.CommandCenter!;

		box.IsCompact = true;

		Assert.AreEqual(30.0, box.Width);

		box.IsCompact = false;

		Assert.AreEqual(260.0, box.Width);
	});

	[TestMethod]
	public void TheHintAndTheTooltip_FollowARebindOfTheFilesPalette() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		var box = studio.View.CommandCenter!;
		string before = box.Hint;

		Assert.AreEqual("Ctrl+P", before);

		KeyBindingOutcome outcome = await keys.Service.ApplyAsync(PaletteModes.Files.CommandId, [new KeyChord(new KeyStroke(KeyCode.F6, KeyModifiers.Control | KeyModifiers.Alt))], KeyBindingConflictPolicy.Replace);

		Assert.AreEqual(KeyBindingOutcome.Succeeded, outcome);
		WpfTestHost.Flush();

		Assert.AreEqual(keys.GetDisplayText(PaletteModes.Files.CommandId), box.Hint);
		Assert.AreNotEqual(before, box.Hint, "The box shows the key that the command has now.");
		StringAssert.Contains((string)box.ToolTip, box.Hint);

		_ = await keys.Service.ResetAsync(PaletteModes.Files.CommandId);
		WpfTestHost.Flush();

		Assert.AreEqual(before, box.Hint, "And the default again after a reset.");
	});

	[TestMethod]
	public void AClosedWindow_NoLongerFollowsTheKeyBindingsOfTheApplication() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		var box = studio.View.CommandCenter!;
		string before = box.Hint;

		// The key bindings live as long as the application; the window of a project that was closed must not be kept alive and refreshed by them.
		_ = await studio.StopAsync();

		KeyBindingOutcome outcome = await keys.Service.ApplyAsync(PaletteModes.Files.CommandId, [new KeyChord(new KeyStroke(KeyCode.F6, KeyModifiers.Control | KeyModifiers.Alt))], KeyBindingConflictPolicy.Replace);

		Assert.AreEqual(KeyBindingOutcome.Succeeded, outcome);
		WpfTestHost.Flush();

		Assert.AreEqual(before, box.Hint, "The closed window did not follow the rebind.");
	});

	[TestMethod]
	public void TheBox_IsCompactBelowNineHundredPixels_AndFullFromThere() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var box = studio.View.CommandCenter!;

		studio.View.Width = 899.0;
		studio.View.UpdateLayout();

		Assert.IsTrue(box.IsCompact, "899 pixels is narrower than the threshold.");

		studio.View.Width = 900.0;
		studio.View.UpdateLayout();

		Assert.IsFalse(box.IsCompact, "900 pixels is wide enough.");

		studio.View.Width = 1000.0;
		studio.View.UpdateLayout();

		Assert.IsFalse(box.IsCompact);
	});
}
