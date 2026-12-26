using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.NativeIcons;
using System.Text.Json;
using TombIDE.Agent;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.GamePage;
using TombIDE.Core.Tests.Support;
using TombIDE.Presentation.Game;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The commands of an agent for the launcher of a project: the rename, the icon, the splash picture and the splash settings are checked as the Game page checks them, refuse what the page
/// would not write without a choice of the user, and the page shows the result before the command answers.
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

		_ = _host.Register(new BrandingCommands(_harness.Parts.Shell, services.LauncherNames, services.Icons, services.Images, services.Splash));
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
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.ChangeSplash, new ChangeSplashArguments(wide, Fix: PictureFix.Resize))).Outcome, "A picture that is not 2 to 1 is not offered Resize.");
		Assert.IsFalse(page.Splash.HasPicture, "A refused picture is not written.");

		SplashAnswer used = Read<SplashAnswer>(await RunAsync(AgentCommandIds.ChangeSplash, new ChangeSplashArguments(wide, Fix: PictureFix.Fill)));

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

	[TestMethod]
	public async Task TheIconOfTheLauncherGetsTheSizesThatItLacks_AndAnIconThatLacksNothingIsRefused()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		string launcher = _harness.Project.FindProjectLauncher() ?? throw new AssertFailedException("No launcher.");

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.ChangeGameIcon, new ChangeIconArguments(AddMissingSizes: true))).Outcome, "The default icon has every size.");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.ChangeGameIcon, new ChangeIconArguments(Reset: true, AddMissingSizes: true))).Outcome, "The default icon needs no sizes.");

		File.WriteAllBytes(launcher, ExecutableIconWriter.Replace(File.ReadAllBytes(launcher), new IconImageSet([IconImage.FromPng(TestImages.Solid(256, 256, 40, 0, 0)), IconImage.FromBitmap(TestImages.Solid(48, 48, 41, 0, 0))])));

		LauncherIconAnswer added = Read<LauncherIconAnswer>(await RunAsync(AgentCommandIds.ChangeGameIcon, new ChangeIconArguments(AddMissingSizes: true)));

		Assert.IsTrue(added.Changed);
		Assert.AreEqual(0, added.MissingSizes.Count);
		CollectionAssert.AreEqual(new[] { 256, 48, 32, 16 }, added.Sizes.ToArray(), "The 32 and 16 pixel images are made from the largest one.");
		Assert.AreEqual(0, page.Icon.Problems.Count, "The page shows the icon with its sizes.");

		// An icon without its 256 pixel image cannot get one from a smaller image.
		File.WriteAllBytes(launcher, ExecutableIconWriter.Replace(File.ReadAllBytes(launcher), new IconImageSet([IconImage.FromBitmap(TestImages.Solid(48, 48, 41, 0, 0))])));

		CommandRunResult refused = await RunAsync(AgentCommandIds.ChangeGameIcon, new ChangeIconArguments(AddMissingSizes: true));

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome);
		StringAssert.Contains(refused.Message, "256");
	}

	[TestMethod]
	public async Task TheSplashSettingsAreChangedByTheRulesOfTheGamePage_AndThePageShowsThem()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		SplashSettingsAnswer read = Read<SplashSettingsAnswer>(await RunAsync(AgentCommandIds.GetSplash, new GetSplashArguments()));

		Assert.IsFalse(read.Changed);
		Assert.IsTrue(read.CanChangeSettings);
		Assert.AreEqual("NotSet", read.Picture.Status);
		Assert.AreEqual(SplashSettings.Default.FontColor.ToHtml(), read.TextColor);
		CollectionAssert.AreEqual(new[] { SplashAccent.None, SplashAccent.AcrylicBlur }, read.AllowedAccents.ToArray());

		// The bars are drawn only around a picture: the page does not let them be changed without one.
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(TopBar: new SplashBarSettings(StartOpacity: 10)))).Outcome);

		// A value that a control would not take is refused, not brought into range, and nothing is written.
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(DisplaySeconds: 6))).Outcome);
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(TextColor: "no color"))).Outcome);
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(Accent: SplashAccent.Gradient))).Outcome, "The page does not offer the gradient.");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunJsonAsync(AgentCommandIds.SetSplashSettings, """{ "accent": "1" }""")).Outcome, "A number is not a name.");
		Assert.AreEqual(SplashSettings.Default, page.Splash.Settings);

		SplashSettingsAnswer changed = Read<SplashSettingsAnswer>(await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(TextColor: "red", Accent: SplashAccent.None, DisplaySeconds: 2.04)));

		Assert.IsTrue(changed.Changed);
		Assert.AreEqual("#FF0000", changed.TextColor);
		Assert.AreEqual(SplashAccent.None, changed.Accent);
		Assert.AreEqual(2.0, changed.DisplaySeconds, "The page keeps one decimal of a second.");
		Assert.AreEqual(new SplashColor(255, 0, 0), page.Splash.FontColor, "The page shows the settings.");
		Assert.AreEqual(2.0, page.Splash.DisplayTimeSeconds);
		Assert.AreEqual("#FF0000", Read<SplashSettingsAnswer>(await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(TextColor: "#F00"))).TextColor, "#RGB is a color.");
		Assert.IsFalse(Read<SplashSettingsAnswer>(await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(TextColor: "#F00"))).Changed, "The file says so already.");

		string wide = _harness.UserFile("wide.png", TestImages.Png(TestImages.Gradient(1200, 400, blue: 30)));

		_ = Read<SplashAnswer>(await RunAsync(AgentCommandIds.ChangeSplash, new ChangeSplashArguments(wide, Fix: PictureFix.Fill)));

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(TopBar: new SplashBarSettings(StartOpacity: 256)))).Outcome);
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunJsonAsync(AgentCommandIds.SetSplashSettings, """{ "topBar": { "flow": "diagonal" } }""")).Outcome);

		SplashSettingsAnswer bars = Read<SplashSettingsAnswer>(await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(TopBar: new SplashBarSettings(SplashGradientFlow.LeftToRight, StartOpacity: 10), BottomBar: new SplashBarSettings(EndColor: "#123456"))));

		Assert.AreEqual(new SplashBarSettings(SplashGradientFlow.LeftToRight, "#404040", 10, "#202020", 192), bars.TopBar, "The values that are not given stay.");
		Assert.AreEqual("#123456", bars.BottomBar.EndColor);
		Assert.AreEqual(SplashGradientFlow.LeftToRight, page.Splash.TopBar.Flow);

		// A change of the user that waits to be written is answered as the page has it, and written before the change of the agent, which starts from it.
		page.Splash.FontColor = new SplashColor(0, 0, 255);

		Assert.AreEqual("#0000FF", Read<SplashSettingsAnswer>(await RunAsync(AgentCommandIds.GetSplash, new GetSplashArguments())).TextColor);

		SplashSettingsAnswer both = Read<SplashSettingsAnswer>(await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(DisplaySeconds: 3)));

		Assert.AreEqual("#0000FF", both.TextColor);
		Assert.AreEqual(3.0, both.DisplaySeconds);

		SplashSettingsAnswer restored = Read<SplashSettingsAnswer>(await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(RestoreDefaults: true)));

		Assert.IsTrue(restored.Changed);
		Assert.AreEqual(SplashSettings.Default, page.Splash.Settings);

		// A file that is not a settings file is never written over.
		File.WriteAllText(restored.SettingsFile, "not a settings file");

		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(TextColor: "red"))).Outcome);
		Assert.AreEqual("not a settings file", File.ReadAllText(restored.SettingsFile));

		SplashSettingsAnswer invalid = Read<SplashSettingsAnswer>(await RunAsync(AgentCommandIds.GetSplash, new GetSplashArguments()));

		Assert.AreEqual("Invalid", invalid.FileStatus);
		Assert.IsFalse(invalid.CanChangeSettings);
	}

	[TestMethod]
	public async Task AProjectWithoutALauncherHasNoSplashScreen()
	{
		_ = await _harness.OpenLegacyAsync();

		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(AgentCommandIds.GetSplash, new GetSplashArguments())).Outcome);
		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(AgentCommandIds.SetSplashSettings, new SetSplashSettingsArguments(TextColor: "red"))).Outcome);
	}

	private Task<CommandRunResult> RunAsync<TArguments>(string id, TArguments arguments)
		=> _host.RunAsync(CommandRunRequest.Create(id, arguments));

	// The arguments as an agent sends them, for a value that the records cannot hold.
	private Task<CommandRunResult> RunJsonAsync(string id, string json)
		=> _host.RunAsync(new CommandRunRequest(id, JsonDocument.Parse(json).RootElement));

	private static T Read<T>(CommandRunResult result)
		=> result.ReadValue<T>() ?? throw new AssertFailedException(result.Outcome + ": " + result.Message);
}
