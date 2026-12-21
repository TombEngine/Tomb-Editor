using Nickelony.Toolkit.Commands;
using TombIDE.Agent;
using TombIDE.Core.Tests.GamePage;
using TombIDE.Core.Tests.Support;
using TombIDE.Presentation.Game;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The commands of an agent for the launcher of a project: the rename, the icon and the splash picture are checked as the Game page checks them, refuse what the page would not write without
/// a choice of the user, and the page shows the result before the command answers.
/// </summary>
[TestClass]
public class BrandingCommandsTests
{
	private GamePageHarness _harness = null!;
	private CommandHost _host = null!;

	[TestInitialize]
	public void Create()
	{
		_harness = new GamePageHarness();
		_host = new CommandHost();

		GameServices services = _harness.Parts.GameServices;

		_ = _host.Register(new BrandingCommands(_harness.Parts.Shell, services.LauncherNames, services.Icons, services.Images));
	}

	[TestCleanup]
	public void Delete()
	{
		_host.Dispose();
		_harness.Dispose();
	}

	[TestMethod]
	public async Task ALauncherIsRenamedToANameThatTheDialogTakes_AndTheGamePageShowsIt()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		string old = _harness.Project.FindProjectLauncher() ?? throw new AssertFailedException("No launcher.");

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.RenameLauncher, new RenameLauncherArguments("tomb4"))).Outcome, "The name of the program of the engine is refused.");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.RenameLauncher, new RenameLauncherArguments("  "))).Outcome, "An empty name is refused.");
		Assert.IsFalse(Read<LauncherRenameAnswer>(await RunAsync(AgentCommandIds.RenameLauncher, new RenameLauncherArguments("PLAY"))).Renamed, "The name that the launcher has changes nothing.");

		LauncherRenameAnswer renamed = Read<LauncherRenameAnswer>(await RunAsync(AgentCommandIds.RenameLauncher, new RenameLauncherArguments("Cool Game.exe")));

		Assert.IsTrue(renamed.Renamed);
		Assert.AreEqual(old, renamed.OldFile);
		Assert.AreEqual(Path.Combine(_harness.Project.Root, "Cool Game.exe"), renamed.NewFile);
		Assert.IsTrue(File.Exists(renamed.NewFile));
		Assert.IsFalse(File.Exists(old));
		Assert.AreEqual("Cool Game.exe", page.Project.LauncherFileName);
	}

	[TestMethod]
	public async Task AnIconThatLacksASizeIsRefusedUnlessTheAgentAsksForTheSizes_AndResetBringsTheDefaultBack()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		string small = _harness.UserFile("small.ico", TestImages.Icon((256, 10), (48, 11), (32, 12)));

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.ChangeGameIcon, new ChangeIconArguments())).Outcome, "A file or a reset is named.");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.ChangeGameIcon, new ChangeIconArguments(small))).Outcome, "The page waits for the user to add the 16 pixel image.");
		Assert.IsTrue(Read<LauncherIconAnswer>(await RunAsync(AgentCommandIds.ChangeGameIcon, new ChangeIconArguments(Reset: true))).IsDefault, "The icon is the default before the change.");

		LauncherIconAnswer used = Read<LauncherIconAnswer>(await RunAsync(AgentCommandIds.ChangeGameIcon, new ChangeIconArguments(small, AddMissingSizes: true)));

		Assert.IsTrue(used.Changed);
		Assert.IsFalse(used.IsDefault);
		Assert.AreEqual(0, used.MissingSizes.Count);
		CollectionAssert.IsSubsetOf(new[] { 256, 48, 32, 16 }, used.Sizes.ToArray());
		Assert.AreEqual("TombIDE.Shell.Game.Icon.Custom", page.Icon.SourceText, "The page shows the new icon.");

		LauncherIconAnswer reset = Read<LauncherIconAnswer>(await RunAsync(AgentCommandIds.ChangeGameIcon, new ChangeIconArguments(Reset: true)));

		Assert.IsTrue(reset.Changed);
		Assert.IsTrue(reset.IsDefault);
		Assert.AreEqual("TombIDE.Shell.Game.Icon.Default", page.Icon.SourceText);
	}

	[TestMethod]
	public async Task ASplashPictureOfTheWrongShapeNeedsAFixThatTheAgentNames_AndRemoveTakesThePictureAway()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		string wide = _harness.UserFile("wide.png", TestImages.Png(TestImages.Gradient(1200, 400, blue: 30)));

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.ChangeSplash, new ChangeSplashArguments(wide))).Outcome, "The page asks the user to choose Fit or Fill.");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.ChangeSplash, new ChangeSplashArguments(wide, Fix: SplashPictureFix.Resize))).Outcome, "A picture that is not 2 to 1 is not offered Resize.");
		Assert.IsFalse(page.Splash.HasPicture, "A refused picture is not written.");

		SplashAnswer used = Read<SplashAnswer>(await RunAsync(AgentCommandIds.ChangeSplash, new ChangeSplashArguments(wide, Fix: SplashPictureFix.Fill)));

		Assert.IsTrue(used.Changed);
		Assert.AreEqual("Custom", used.Status);
		Assert.AreEqual(used.Width, used.Height * 2, "The launcher takes a 2 to 1 picture.");
		Assert.AreEqual(0, used.Problems.Count);
		Assert.IsTrue(page.Splash.HasPicture, "The page shows the picture.");

		SplashAnswer removed = Read<SplashAnswer>(await RunAsync(AgentCommandIds.ChangeSplash, new ChangeSplashArguments(Remove: true)));

		Assert.IsTrue(removed.Changed);
		Assert.AreEqual("NotSet", removed.Status);
		Assert.IsNull(removed.PictureFile);
		Assert.IsFalse(page.Splash.HasPicture);
		Assert.IsFalse(Read<SplashAnswer>(await RunAsync(AgentCommandIds.ChangeSplash, new ChangeSplashArguments(Remove: true))).Changed, "Nothing is left to remove.");
	}

	private Task<CommandRunResult> RunAsync<TArguments>(string id, TArguments arguments)
		=> _host.RunAsync(CommandRunRequest.Create(id, arguments));

	private static T Read<T>(CommandRunResult result)
		=> result.ReadValue<T>() ?? throw new AssertFailedException(result.Outcome + ": " + result.Message);
}
