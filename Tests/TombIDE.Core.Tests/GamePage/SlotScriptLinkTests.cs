using TombIDE.Core.Game;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// "Go to Gameflow.lua", "Go to Settings.lua" and the game flow link of a TRX game (owner decision 2026-11-29): the link opens the script in the Scripting Studio of the session with the caret at the
/// picture's name, or where the name would be added; a session without a studio disables it and says why.
/// </summary>
[TestClass]
public class SlotScriptLinkTests
{
	private GamePageHarness _harness = null!;

	[TestInitialize]
	public void CreateHarness()
		=> _harness = new GamePageHarness();

	[TestCleanup]
	public void DisposeHarness()
		=> _harness.Dispose();

	private static SlotActionViewModel Link(ImageSlotViewModel slot)
		=> slot.Actions.Single(static action => action.AutomationId.EndsWith("ScriptLink", StringComparison.Ordinal));

	[TestMethod]
	public async Task TheLinkOpensTheScriptAtTheNameOfThePictureAndBringsTheStudioIntoView()
	{
		var requests = new RecordingScriptRequests();

		_harness.Parts.Studios.Configure = studio => studio.ScriptRequests = requests;

		await _harness.OpenAsync(EngineIds.Ten);

		ImageSlotViewModel title = _harness.Slot("title-loading-screen");
		SlotActionViewModel link = Link(title);

		Assert.AreEqual("TombIDE.Shell.Game.Action.ScriptLink(Gameflow.lua)", link.Label);
		Assert.AreEqual("TombIDE.Shell.Game.Action.ScriptLinkTooltip(Gameflow.lua)", link.Tooltip);
		Assert.IsTrue(link.Command.CanExecute(null));

		await title.ScriptLinkCommand.ExecuteAsync(null);

		ScriptLocation opened = requests.Opened.Single();
		string line = File.ReadAllLines(opened.File)[opened.Line];

		Assert.AreEqual(Path.Combine(_harness.Project.ScriptDirectory, "Gameflow.lua"), opened.File);
		Assert.IsTrue(line.Contains("loadScreenFile", StringComparison.Ordinal), line);
		Assert.IsTrue(line[opened.Column..].StartsWith("Screens", StringComparison.Ordinal), "The caret is on the name of the picture.");
		Assert.AreEqual(ShellPageIds.Script, _harness.Session.Navigation.Current?.PageId, "The Script page is in front.");
	}

	[TestMethod]
	public async Task ATrxGameLinksToItsGameFlowFileAtTheNameOfThePicture()
	{
		var requests = new RecordingScriptRequests();

		_harness.Parts.Studios.Configure = studio => studio.ScriptRequests = requests;

		await _harness.OpenAsync(EngineIds.Tr1x, "Remastered");

		ImageSlotViewModel legal = _harness.Slot("legal-screen");

		Assert.AreEqual("TombIDE.Shell.Game.Action.ScriptLink(gameflow.json5)", Link(legal).Label);

		await legal.ScriptLinkCommand.ExecuteAsync(null);

		ScriptLocation opened = requests.Opened.Single();

		Assert.AreEqual("gameflow.json5", Path.GetFileName(opened.File).ToLowerInvariant());
		Assert.IsTrue(File.ReadAllLines(opened.File)[opened.Line][opened.Column..].StartsWith("legal", StringComparison.Ordinal), "The caret is on the legal screen's name.");
	}

	[TestMethod]
	public async Task AScriptThatNamesNoPictureOpensWhereTheNameWouldBeAdded()
	{
		var requests = new RecordingScriptRequests();

		_harness.Parts.Studios.Configure = studio => studio.ScriptRequests = requests;

		await _harness.OpenAsync(EngineIds.Ten);

		string gameflow = Path.Combine(_harness.Project.ScriptDirectory, "Gameflow.lua");

		File.WriteAllLines(gameflow, File.ReadAllLines(gameflow).Where(static line => !line.Contains("SetIntroImagePath", StringComparison.Ordinal)));

		await _harness.Page.RefreshAsync();

		ImageSlotViewModel intro = _harness.Slot("intro-image");

		await intro.ScriptLinkCommand.ExecuteAsync(null);

		ScriptLocation opened = requests.Opened.Single();
		string[] lines = File.ReadAllLines(gameflow);

		Assert.AreEqual(gameflow, opened.File);
		Assert.IsTrue(opened.Line > 0 && opened.Column == 0, "After the comments that open the file.");
		Assert.IsFalse(lines[opened.Line].TrimStart().StartsWith("--", StringComparison.Ordinal), "The call would be added before the first statement.");
	}

	[TestMethod]
	public async Task ASessionWithoutAStudioDisablesTheLinkAndTheTooltipSaysWhy()
	{
		await _harness.OpenAsync(EngineIds.Ten);

		ImageSlotViewModel title = _harness.Slot("title-loading-screen");
		SlotActionViewModel link = Link(title);

		Assert.IsFalse(_harness.Session.ScriptRequests.CanOpenAt);
		Assert.IsFalse(link.Command.CanExecute(null), "Nothing can show the script.");
		Assert.AreEqual("TombIDE.Shell.Game.Action.ScriptLinkUnavailable(Gameflow.lua)", link.Tooltip);
	}

	[TestMethod]
	public async Task TheLinkIsDisabledWhenTheScriptIsNotThere()
	{
		var requests = new RecordingScriptRequests();

		_harness.Parts.Studios.Configure = studio => studio.ScriptRequests = requests;

		await _harness.OpenAsync(EngineIds.Ten);

		File.Delete(Path.Combine(_harness.Project.ScriptDirectory, "Gameflow.lua"));

		await _harness.Page.RefreshAsync();

		Assert.IsFalse(Link(_harness.Slot("title-loading-screen")).Command.CanExecute(null));
		Assert.AreEqual(0, requests.Opened.Count);
	}
}
