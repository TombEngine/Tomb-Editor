using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Tests.Editing;

/// <summary>
/// The editing commands of the quality-of-life slice (owner feedback 2): what each one does to the active editor, the keys it declares, and that it is unavailable, with
/// the reason, while no editor is open.
/// </summary>
[TestClass]
public class EditorFeatureCommandsTests
{
	private static async Task<ScriptEditorView> OpenAsync(StudioHarness studio, string name)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, name));

		return documents.ActiveView!;
	}

	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	private static void Seed(StudioHarness studio)
	{
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
		File.WriteAllText(Path.Combine(studio.Root, "Brackets.txt"), "(a [b] c)\r\n");
	}

	[TestMethod]
	public void GoToBracket_MovesTheCaretToThePartnerOfTheBracketItTouches() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Brackets.txt");

		view.Editor.CaretOffset = 0;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditGoToBracket));
		Assert.IsTrue(view.Editor.CaretOffset >= 8, $"The caret went to the closing bracket: {view.Editor.CaretOffset}");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditGoToBracket));
		Assert.IsTrue(view.Editor.CaretOffset <= 1, $"And back to the first one: {view.Editor.CaretOffset}");
	});

	[TestMethod]
	public void GoToBracket_HasTheKeyOfVisualStudioCode_AndIsUnavailableWithNoEditor() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		string text = keys.GetDisplayText(EditorCommandIds.EditGoToBracket);

		StringAssert.Contains(text, "Shift");
		StringAssert.Contains(text, "\\");

		_ = await studio.Services.GetRequiredService<DocumentSession>().Closer.CloseAllAsync();

		Assert.IsFalse(studio.Provider.GetRequiredService<CommandHost>().CanRun(EditorCommandIds.EditGoToBracket));
	});
}
