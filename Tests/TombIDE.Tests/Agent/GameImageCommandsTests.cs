using Nickelony.Toolkit.Commands;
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
/// The commands of an agent for the in-game pictures: a picture is checked by the rules of its slot as the Game page checks a file that the user chose, a picture that needs a fix is
/// refused until the agent names the fixes that the page offers for it, Use Blank and Reset to default act as the page does, and the page shows the result before the command answers.
/// </summary>
[TestClass]
public class GameImageCommandsTests
{
	private GamePageHarness _harness = null!;
	private CommandHost _host = null!;

	[TestInitialize]
	public void Create()
	{
		_harness = new GamePageHarness();
		_host = new CommandHost();

		_ = _host.Register(new GameImageCommands(_harness.Parts.Shell, _harness.Parts.GameServices.Images));
	}

	[TestCleanup]
	public void Delete()
	{
		_host.Dispose();
		_harness.Dispose();
	}

	[TestMethod]
	public async Task TheSlotsOfTheEngineAreListedWithWhatTheyHoldAndTake()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		GameImageListAnswer list = Read<GameImageListAnswer>(await RunAsync(AgentCommandIds.ListGameImages, new ListGameImagesArguments()));

		CollectionAssert.AreEqual(new[] { "loading-screen", "title-logo" }, list.Slots.Select(static slot => slot.Id).ToArray());

		GameImageEntry loading = list.Slots[0];

		Assert.AreEqual("Default", loading.Status);
		Assert.AreEqual(_harness.EngineFile("load.bmp"), loading.PictureFile);
		Assert.AreEqual(64, loading.Width);
		Assert.IsTrue(loading.CanUseBlank);
		Assert.IsFalse(loading.CanReset, "The picture is the one of the engine.");
		Assert.AreEqual(0, loading.Problems.Count);
		CollectionAssert.Contains(list.Slots[1].AllowedSizes.ToArray(), "512 x 256", "The logo has the size of uklogo.pak.");
	}

	[TestMethod]
	public async Task APictureThatNeedsFixesIsRefusedUntilTheAgentNamesThem_AndIsWrittenAsThePageWritesIt()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		byte[] pak = File.ReadAllBytes(_harness.EngineFile("data/uklogo.pak"));

		// A PNG of 600 x 300 pixels with a translucent pixel: the size and the transparency are both wrong for the game.
		string logo = _harness.UserFile("logo.png", TestImages.Png(TestImages.With(TestImages.Solid(600, 300, 10, 120, 200, 255), 5, 5, 255, 0, 0, 100)));

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("title-logo"))).Outcome, "A file, blank or reset is named.");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("title-logo", logo, Blank: true))).Outcome, "Only one of them.");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("sky", logo))).Outcome, "The slot is one of the engine.");

		CommandRunResult unfixed = await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("title-logo", logo));

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, unfixed.Outcome, "The page waits for the user to choose the fixes.");
		StringAssert.Contains(unfixed.Message, "Fixes: ", "The refusal names the fixes.");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("title-logo", logo, [PictureFix.Fit]))).Outcome, "The transparency is still wrong.");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("title-logo", logo, [PictureFix.SaveBothAsPng]))).Outcome, "A fix that is not offered is refused.");
		CollectionAssert.AreEqual(pak, File.ReadAllBytes(_harness.EngineFile("data/uklogo.pak")), "A refused picture is not written.");

		GameImageAnswer used = Read<GameImageAnswer>(await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("title-logo", logo, [PictureFix.Fit, PictureFix.RoundAlpha])));

		Assert.IsTrue(used.Changed);
		Assert.AreEqual("Custom", used.Slot.Status);
		Assert.AreEqual(0, used.Slot.Problems.Count);
		Assert.AreEqual(512, UkLogoPak.RawToPixels(UkLogoPak.Unpack(File.ReadAllBytes(_harness.EngineFile("data/uklogo.pak")))).Width, "The logo is fitted into 512 x 256.");
		Assert.IsTrue(_harness.Slot("title-logo").HasPicture, "The page shows the logo.");
		StringAssert.Contains(_harness.Slot("title-logo").StatusText, "TombIDE.Shell.Game.Status.Custom");
	}

	[TestMethod]
	public async Task UseBlankAndResetActAsOnThePage_AndAskNothingOfASlotThatHoldsThemAlready()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		byte[] before = File.ReadAllBytes(_harness.EngineFile("load.bmp"));
		byte[] picture = TestImages.Bitmap24(TestImages.Gradient(80, 60, blue: 200));

		Assert.IsFalse(Read<GameImageAnswer>(await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("loading-screen", Reset: true))).Changed, "The picture is the one of the engine already.");
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("loading-screen", Fixes: [PictureFix.Fit], Blank: true))).Outcome, "A fix is for a file.");

		GameImageAnswer used = Read<GameImageAnswer>(await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("loading-screen", _harness.UserFile("my loading.bmp", picture))));

		Assert.AreEqual("Custom", used.Slot.Status);
		Assert.IsTrue(used.Slot.CanReset);
		CollectionAssert.AreEqual(picture, File.ReadAllBytes(_harness.EngineFile("load.bmp")), "A 24-bit bitmap is copied as it is.");

		GameImageAnswer blank = Read<GameImageAnswer>(await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("loading-screen", Blank: true)));

		Assert.IsTrue(blank.Changed);
		Assert.AreEqual("Blank", blank.Slot.Status);
		Assert.IsTrue(_harness.Slot("loading-screen").IsBlank, "The page shows the blank.");
		Assert.IsFalse(Read<GameImageAnswer>(await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("loading-screen", Blank: true))).Changed);

		GameImageAnswer reset = Read<GameImageAnswer>(await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("loading-screen", Reset: true)));

		Assert.IsTrue(reset.Changed);
		Assert.AreEqual("Default", reset.Slot.Status);
		CollectionAssert.AreEqual(before, File.ReadAllBytes(_harness.EngineFile("load.bmp")));
	}

	[TestMethod]
	public async Task AnEngineWithoutSlotsHasNothingToSet()
	{
		_ = await _harness.OpenAsync(EngineIds.Tr2Main, "Old Engine");

		Assert.AreEqual(0, Read<GameImageListAnswer>(await RunAsync(AgentCommandIds.ListGameImages, new ListGameImagesArguments())).Slots.Count);
		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(AgentCommandIds.SetGameImage, new SetGameImageArguments("loading-screen", Blank: true))).Outcome);
	}

	private Task<CommandRunResult> RunAsync<TArguments>(string id, TArguments arguments)
		=> _host.RunAsync(CommandRunRequest.Create(id, arguments));

	private static T Read<T>(CommandRunResult result)
		=> result.ReadValue<T>() ?? throw new AssertFailedException(result.Outcome + ": " + result.Message);
}
