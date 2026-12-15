using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Tests.Commands;

/// <summary>
/// The key catalog of the studio as one composition (plan "Core commands"): every slice declares its keys, no chord belongs to two commands, and every
/// declared command exists.
/// </summary>
[TestClass]
public class KeyCatalogTests
{
	private sealed class NoEditorFocus : IEditorFocusProbe
	{
		public bool IsEditorFocused => false;
	}

	[TestMethod]
	public void TheKeysOfEverySliceFormOneCatalog_OnWindowsAndOnMacOS() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var contributors = studio.Provider.GetServices<IKeyBindingContributor>().ToArray();
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsTrue(contributors.Length >= 4, "The core, tab, navigation and palette slices each declare keys.");

		string folder = Path.Combine(Path.GetTempPath(), "tomb-key-catalog-" + Guid.NewGuid().ToString("N"));

		try
		{
			foreach (PrimaryModifierProfile primary in new[] { PrimaryModifierProfile.Windows, PrimaryModifierProfile.Linux, PrimaryModifierProfile.MacOS })
			{
				WorkbenchKeyBinding[] declarations = [.. contributors.SelectMany(contributor => contributor.CreateKeyBindings(primary))];

				// Creating the catalog throws when a chord belongs to two commands, or a command is declared twice.
				WorkbenchKeyBindings keys = await WorkbenchKeyBindings.CreateAsync(
					commands,
					declarations,
					Path.Combine(folder, primary.Modifier + ".json"),
					new NoEditorFocus());

				CollectionAssert.AreEqual(Array.Empty<string>(), keys.FindUnknownCommands(commands.Catalog).ToArray(), "Every declared command is registered. " + primary.Modifier);
			}
		}
		finally
		{
			if (Directory.Exists(folder))
				Directory.Delete(folder, recursive: true);
		}
	});

	[TestMethod]
	public void TheStudioCatalogHasNoUnknownCommand_AndTheCoreCommandsShowTheirKeys() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		CollectionAssert.AreEqual(Array.Empty<string>(), keys.FindUnknownCommands(commands.Catalog).ToArray());

		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.FileSave), "S");
		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.FileSaveAll), "Shift");
		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.EditUndo), "Z");
		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.EditFind), "F");
	});
}
