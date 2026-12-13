using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.KeyBindings;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Languages.Lua;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Palette;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// F1 is "Type first available ID" in an IrisScript editor, as it was in the classic TombIDE (owner round 6, F101), and it opens the Quick Pick nowhere. Ctrl+Shift+P keeps the Quick Pick.
/// The tests press the key through the real key bindings of the studio, with the focus probe saying that an editor has the focus (the system focus of a window cannot be had in every run).
/// </summary>
[TestClass]
public class TypeFirstAvailableIdKeyTests
{
	private const string ScriptText = "[Level]\r\nTriggerGroup= 1, $2000, 80, $FF\r\nTriggerGroup= ";

	private static readonly KeyPress s_f1 = new(KeyCode.F1, null, KeyModifiers.None);
	private static readonly KeyPress s_commandsKey = new(KeyCode.P, KeyCode.P, KeyModifiers.Control | KeyModifiers.Shift);

	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				_ = Directory.CreateDirectory(Path.Combine(studio.Root, "Engine"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), ScriptText);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nA\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Levels.lua"), "Levels = {}\r\n");
			},
			configure: static services =>
			{
				services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua));
				services.AddSingleton(new LuaServerOverride(static binding => new LuaModuleTests.ProbeProvider(binding.BindingRoot)));
				services.AddSingleton<IEditorFocusProbe>(new FixedFocus());
			});

	private static async Task<WorkbenchKeyBindings> KeysOf(StudioHarness studio)
		=> await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

	[TestMethod]
	public void F1InAnIrisScriptEditor_TypesTheFirstAvailableId() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var palette = studio.Provider.GetRequiredService<PaletteHost>();
		ScriptEditorView? view = DocumentSession.GetView(documents.Layout.ActiveTab);
		WorkbenchKeyBindings keys = await KeysOf(studio);

		Assert.IsNotNull(view, "An IrisScript editor is open.");

		view.Editor.CaretOffset = view.Editor.Document.TextLength;

		Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(s_f1));

		await WpfTestHost.WaitUntilAsync(() => view.Editor.Text.EndsWith("TriggerGroup= 2", StringComparison.Ordinal), "F1 to type the first free index");

		Assert.IsFalse(palette.IsOpen, "F1 does not open the Quick Pick.");
		Assert.AreEqual("F1", keys.GetDisplayText(IrisScriptCommandIds.TypeFirstAvailableId));
	});

	[TestMethod]
	public void F1InALuaEditorAndInAPlainTextEditor_RunsNothingAndOpensNoQuickPick() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var palette = studio.Provider.GetRequiredService<PaletteHost>();
		WorkbenchKeyBindings keys = await KeysOf(studio);

		foreach (string name in new[] { "Levels.lua", Path.Combine("..", "Notes.md") })
		{
			string path = Path.Combine(studio.ScriptFolder, name);

			if (!File.Exists(path))
				File.WriteAllText(path, "text\r\n");

			EditorTab? tab = await documents.OpenAsync(path);

			Assert.IsNotNull(tab, name);

			ScriptEditorView? view = DocumentSession.GetView(tab);

			Assert.IsNotNull(view, name);

			string before = view.Editor.Text;

			view.Editor.CaretOffset = view.Editor.Document.TextLength;

			Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(s_f1), name);
			Assert.AreEqual(before, view.Editor.Text, name);
			Assert.IsFalse(palette.IsOpen, name);
		}
	});

	[TestMethod]
	public void F1InTheStringTableEditor_RunsNothingBecauseTheCommandIsUnavailableThere_AndOpensNoQuickPick() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var palette = studio.Provider.GetRequiredService<PaletteHost>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		WorkbenchKeyBindings keys = await KeysOf(studio);

		// A language file opens in the designer of its string table, which is no script text: the command acts on the text of an IrisScript script, so there is nothing for F1 to type into.
		EditorTab? tab = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "English.txt"));

		Assert.IsNotNull(tab);
		Assert.IsTrue(documents.IsDesigner(DocumentSession.EditorOf(tab)), "The language file is in its string table editor.");
		Assert.AreSame(tab, documents.Layout.ActiveTab);

		string[] before = [.. documents.Views.Select(static view => view.Editor.Text)];

		commands.RaiseCommandStateChanged();

		Assert.IsFalse(commands.CanRun(IrisScriptCommandIds.TypeFirstAvailableId), "The command is unavailable while a designer is the active document.");
		Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(s_f1), "F1 is left alone in the string table editor.");
		Assert.IsFalse(palette.IsOpen, "F1 does not open the Quick Pick there either.");
		CollectionAssert.AreEqual(before, documents.Views.Select(static view => view.Editor.Text).ToArray(), "No text was typed into any editor.");
	});

	[TestMethod]
	public void CtrlShiftP_StillOpensTheQuickPick_AndNoCommandOfTheStudioKeepsF1ForTheQuickPick() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var palette = studio.Provider.GetRequiredService<PaletteHost>();
		WorkbenchKeyBindings keys = await KeysOf(studio);

		Assert.AreEqual("Ctrl+Shift+P", keys.GetDisplayText(PaletteModes.Commands.CommandId));
		Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(s_commandsKey));
		Assert.IsTrue(palette.IsOpen);

		// F1 is bound once in the whole catalog, to the one command that wants it.
		string[] owners = [.. keys.Descriptors.Where(static descriptor => descriptor.DefaultBindings.Contains(new KeyChord(new KeyStroke(KeyCode.F1, KeyModifiers.None)))).Select(static descriptor => descriptor.CommandId)];

		CollectionAssert.AreEqual(new[] { IrisScriptCommandIds.TypeFirstAvailableId }, owners);
	});

	[TestMethod]
	public void TheClassicTombIdePreset_AgreesWithF1() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		WorkbenchKeyBindings keys = await KeysOf(studio);
		var f1 = new KeyChord(new KeyStroke(KeyCode.F1, KeyModifiers.None));

		Assert.AreEqual(1, keys.Descriptors.Single(static descriptor => descriptor.CommandId == IrisScriptCommandIds.TypeFirstAvailableId).DefaultBindings.Count(chord => chord == f1), "F1 is a default of the command, so the classic keys need no entry for it.");
		Assert.IsFalse(KeyboardClassicPreset.Keys.ContainsKey(IrisScriptCommandIds.TypeFirstAvailableId), "The preset lists only the commands whose keys differ from the defaults.");
		Assert.IsFalse(KeyboardClassicPreset.Keys.Values.Any(chords => chords.Contains(f1)), "No command of the preset takes F1 from the command.");
		Assert.IsFalse(KeyboardClassicPreset.Keys.Keys.Any(id => id == PaletteModes.Commands.CommandId), "The preset gives the Quick Pick nothing on F1 either.");

		await Task.CompletedTask;
	});

	private sealed class FixedFocus : IEditorFocusProbe
	{
		public bool IsEditorFocused => true;
	}
}
