using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.LevelData;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Tests.Parity;

/// <summary>
/// The menus, toolbars and commands of the studio for each engine, written as text, so a parity pass over the studio can be run
/// again: the menu bar as the user sees it (title, shortcut, check and state of each entry), the toolbars (the name and the keys that a screen reader reads), and every command of the
/// catalog with its place and key.
/// </summary>
/// <remarks>
/// <para>
/// Run it on demand: set the environment variable <c>TOMBIDE_PARITY_DUMP</c> to the folder for the dump and run <c>dotnet test --filter TestCategory=Parity</c>. It writes
/// <c>&lt;engine&gt;.txt</c> to that folder and prints the folder. Without the variable the test is inconclusive and writes nothing, so the whole suite leaves no files behind. A copy of an
/// earlier dump compared with the new one (a plain text diff) shows what a change did to the menus and the keys.
/// </para>
/// <para>
/// The test asserts only that the dump is not empty and that each engine has the menus every engine has, so it cannot fail for the content that a pass is meant to read.
/// </para>
/// </remarks>
[TestClass]
public class ParityDump
{
	private const string FolderVariable = "TOMBIDE_PARITY_DUMP";

	private static readonly (string Name, TRVersion.Game Game, string MainScript, bool HasLanguageFile)[] s_engines =
	[
		("TR4", TRVersion.Game.TR4, "Script.txt", true),
		("TRNG", TRVersion.Game.TRNG, "Script.txt", true),
		("TR2", TRVersion.Game.TR2, "Script.txt", true),
		("TR3", TRVersion.Game.TR3, "Script.txt", true),
		("TR1X", TRVersion.Game.TR1X, "gameflow.json5", false),
		("TombEngine", TRVersion.Game.TombEngine, "Gameflow.lua", false)
	];

	private static string? OutputFolder
		=> Environment.GetEnvironmentVariable(FolderVariable) is { Length: > 0 } folder ? folder : null;

	[TestMethod]
	[TestCategory("Parity")]
	public void TheMenusToolbarsAndCommandsOfEveryEngine_AreWrittenToTextFiles()
	{
		if (OutputFolder is not { } outputFolder)
		{
			Assert.Inconclusive($"Set {FolderVariable} to the folder for the dump to write the menus, toolbars and commands.");

			return;
		}

		WriteDump(outputFolder);
	}

	private static void WriteDump(string outputFolder) => WpfTestHost.RunAsync(async () =>
	{
		_ = Directory.CreateDirectory(outputFolder);

		foreach ((string name, TRVersion.Game game, string mainScript, bool hasLanguageFile) in s_engines)
		{
			await using StudioHarness studio = await StudioHarness.StartAsync(
				seed: studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, mainScript), mainScript.EndsWith(".lua", StringComparison.Ordinal) ? "-- gameflow\n" : "[Language]\r\n"),
				gameVersion: game,
				mainScriptName: mainScript,
				hasLanguageFile: hasLanguageFile);

			// The surface rebuilds once after the last registration, one dispatcher turn later.
			WpfTestHost.Flush();

			string text = await DumpAsync(name, studio);

			File.WriteAllText(Path.Combine(outputFolder, name + ".txt"), text);

			Assert.IsTrue(text.Contains("- File [", StringComparison.Ordinal) && text.Contains("- Edit [", StringComparison.Ordinal) && text.Contains("- View [", StringComparison.Ordinal), $"{name}: the File, Edit and View menus.");
		}

		Console.WriteLine("The menus, toolbars and commands were written to " + outputFolder);
	});

	private static async Task<string> DumpAsync(string name, StudioHarness studio)
	{
		var text = new StringBuilder();

		_ = text.AppendLine("# " + name).AppendLine("## Menus");

		foreach (MenuItem menu in studio.View.Menu.Items.OfType<MenuItem>())
			WriteMenu(text, menu, depth: 0);

		_ = text.AppendLine("## Toolbars");

		var surfaces = studio.Services.GetRequiredService<StudioSurfaceHost>();

		foreach (string toolbarName in WorkbenchFactory.ToolbarNames.Append("Explorer"))
		{
			if (surfaces.CreateToolbar(toolbarName) is not { } toolbar)
				continue;

			_ = text.AppendLine("- " + toolbarName);

			foreach (object item in toolbar.Items)
			{
				if (item is ButtonBase button)
				{
					string label = button.Content is StackPanel panel ? string.Concat(panel.Children.OfType<TextBlock>().Select(static block => block.Text)) : string.Empty;
					string automationName = System.Windows.Automation.AutomationProperties.GetName(button);
					string keys = System.Windows.Automation.AutomationProperties.GetAcceleratorKey(button);

					_ = text.AppendLine($"  - name={automationName} keys=[{keys}] label={label} enabled={button.IsEnabled} toggle={button is ToggleButton}");
				}
				else
				{
					_ = text.AppendLine("  ---");
				}
			}
		}

		_ = text.AppendLine("## Commands (id | title | menu | toolbar | key)");

		var host = studio.Provider.GetRequiredService<CommandHost>();
		WorkbenchKeyBindings keyBindings = await studio.Services.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		foreach (CommandDescriptor descriptor in host.Catalog.Descriptors.OrderBy(static descriptor => descriptor.Id, StringComparer.Ordinal))
		{
			_ = text.AppendLine($"{descriptor.Id} | {descriptor.Title} | menu={descriptor.MenuPlacement?.Container} | toolbar={descriptor.ToolbarPlacement?.Container} | key={keyBindings.GetDisplayText(descriptor.Id)}");
		}

		return text.ToString();
	}

	private static void WriteMenu(StringBuilder text, MenuItem item, int depth)
	{
		string indent = new(' ', depth * 2);

		_ = text.AppendLine($"{indent}- {MenuHeader.Of(item.Header)} [{item.InputGestureText}] checkable={item.IsCheckable} checked={item.IsChecked} enabled={item.IsEnabled} access={MenuHeader.KeyOf(item.Header)}");

		foreach (object child in item.Items)
		{
			if (child is MenuItem entry)
				WriteMenu(text, entry, depth + 1);
			else if (child is Separator)
				_ = text.AppendLine($"{indent}  ---");
		}
	}
}
