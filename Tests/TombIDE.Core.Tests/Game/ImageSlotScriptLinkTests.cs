using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The place that the link of a slot to its script goes to, in a real project of each engine (owner decision 2026-11-29): the state of the slot has the file and the line, and the store finds it
/// again from the script as it is on disk when the link is used.
/// </summary>
[TestClass]
public class ImageSlotScriptLinkTests : ImageSlotStoreTestBase
{
	private static string[] Lines(string file)
		=> File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

	[TestMethod]
	public async Task TheLoadScreenOfTheTitleOfTheTombEngineLinksToItsLineInGameflowLua()
	{
		Project project = Game.CreateProject(EngineIds.Ten);

		ImageSlotState title = await ReadAsync(project, "title-loading-screen");

		Assert.IsNotNull(title.ScriptLocation);
		Assert.AreEqual(Path.Combine(project.ScriptDirectory, "Gameflow.lua"), title.ScriptLocation.File);

		string line = Lines(title.ScriptLocation.File)[title.ScriptLocation.Line];

		Assert.IsTrue(line.Contains("loadScreenFile", StringComparison.Ordinal) && line.Contains(@"Screens\\main.png", StringComparison.Ordinal), line);
		Assert.IsTrue(line[title.ScriptLocation.Column..].StartsWith("Screens", StringComparison.Ordinal), "The caret is on the name inside its quotes.");
	}

	[TestMethod]
	public async Task TheIntroImageLinksToItsCallAndTheLogoLinksToTheTopOfSettingsLua()
	{
		Project project = Game.CreateProject(EngineIds.Ten);

		ImageSlotState intro = await ReadAsync(project, "intro-image");
		ImageSlotState logo = await ReadAsync(project, "title-logo");

		Assert.IsTrue(Lines(intro.ScriptLocation!.File)[intro.ScriptLocation.Line].Contains("SetIntroImagePath", StringComparison.Ordinal));

		// The script does not name the logo: its settings are in Settings.lua, which opens at the top.
		string settings = Path.Combine(project.ScriptDirectory, "Settings.lua");

		if (File.Exists(settings))
			Assert.AreEqual(new ScriptLocation(settings, 0, 0), logo.ScriptLocation);
		else
			Assert.IsNull(logo.ScriptLocation, "A project without Settings.lua has nothing to open.");
	}

	[TestMethod]
	public async Task AFixedPictureOfTheTombEngineThatHasNoLinkHasNoLocation()
	{
		Project project = Game.CreateProject(EngineIds.Ten);

		ImageSlotState loading = await ReadAsync(project, "loading-screen");

		Assert.IsNull(loading.ScriptLocation);
	}

	[TestMethod]
	[DataRow(EngineIds.Tr1x, "legal-screen")]
	[DataRow(EngineIds.Tr1x, "menu-image")]
	[DataRow(EngineIds.Tr2x, "legal-screen")]
	[DataRow(EngineIds.Tr3x, "menu-image")]
	public async Task ThePicturesOfATrxGameLinkToTheirLineInItsGameFlowFile(string engine, string slot)
	{
		Project project = Game.CreateProject(engine);

		ImageSlotState state = await ReadAsync(project, slot);

		Assert.AreEqual("gameflow.json5", Slot(project, slot).ScriptLinkFile);
		Assert.IsNotNull(state.ScriptLocation);
		Assert.AreEqual(state.ScriptFile, state.ScriptLocation.File);
		Assert.AreEqual("gameflow.json5", Path.GetFileName(state.ScriptLocation.File).ToLowerInvariant());
		Assert.IsTrue(Lines(state.ScriptLocation.File)[state.ScriptLocation.Line][state.ScriptLocation.Column..].StartsWith(state.ReferenceName!, StringComparison.Ordinal), "The caret is on the name.");
	}

	[TestMethod]
	public async Task WhenTheScriptNamesNoPictureYetTheLocationIsWhereTheNameWouldBeAdded()
	{
		Project project = Game.CreateProject(EngineIds.Ten);
		string gameflow = Path.Combine(project.ScriptDirectory, "Gameflow.lua");
		string[] kept = [.. File.ReadAllLines(gameflow).Where(static line => !line.Contains("SetIntroImagePath", StringComparison.Ordinal))];

		File.WriteAllLines(gameflow, kept);

		ImageSlotState intro = await ReadAsync(project, "intro-image");

		Assert.AreEqual(ImageSlotStatus.NotSet, intro.Status);
		Assert.IsNotNull(intro.ScriptLocation, "The slot still links to the script.");
		Assert.AreEqual(gameflow, intro.ScriptLocation.File);
		string[] lines = Lines(gameflow);

		Assert.AreEqual(0, intro.ScriptLocation.Column);
		Assert.IsTrue(lines[..intro.ScriptLocation.Line].All(static line => line.Trim().Length == 0 || line.TrimStart().StartsWith("--", StringComparison.Ordinal)), "Only the comments that open the file are above it.");
		Assert.IsFalse(lines[intro.ScriptLocation.Line].TrimStart().StartsWith("--", StringComparison.Ordinal), "The call would be added before the first statement.");
	}

	[TestMethod]
	public async Task TheLocationIsFoundAgainFromTheScriptAsItIsNow()
	{
		Project project = Game.CreateProject(EngineIds.Ten);
		string gameflow = Path.Combine(project.ScriptDirectory, "Gameflow.lua");
		ImageSlot slot = Slot(project, "intro-image");

		ScriptLocation? before = await Store.FindScriptLocationAsync(() => project, slot);

		// Three lines are put in front of the script after the page was read.
		File.WriteAllText(gameflow, "-- a\n-- b\n-- c\n" + File.ReadAllText(gameflow));

		ScriptLocation? after = await Store.FindScriptLocationAsync(() => project, slot);

		Assert.AreEqual(before!.Line + 3, after!.Line);
		Assert.AreEqual(before.Column, after.Column);
	}

	[TestMethod]
	public async Task AScriptThatIsNotThereHasNoLocationAndTheSlotSaysSo()
	{
		Project project = Game.CreateProject(EngineIds.Ten);

		File.Delete(Path.Combine(project.ScriptDirectory, "Gameflow.lua"));

		ImageSlotState title = await ReadAsync(project, "title-loading-screen");

		Assert.AreEqual(ImageSlotStatus.ScriptMissing, title.Status);
		Assert.IsNull(title.ScriptLocation);
		Assert.IsNull(await Store.FindScriptLocationAsync(() => project, Slot(project, "title-loading-screen")));
	}
}
