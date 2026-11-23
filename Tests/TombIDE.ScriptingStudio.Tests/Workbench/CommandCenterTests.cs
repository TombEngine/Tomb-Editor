using Microsoft.Extensions.DependencyInjection;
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
}
