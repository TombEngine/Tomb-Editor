using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// A TGA file is accepted for every slot, read with Pfim and always converted to the type that the slot keeps (owner decision 2026-11-29).
/// </summary>
[TestClass]
public class ImageSlotStoreTgaTests : ImageSlotStoreTestBase
{
	[TestMethod]
	public async Task ATgaIsConvertedAndTheNameInTheGameFlowFollowsIt()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		string gameflow = GameWorkspace.Engine(project, "cfg/tr1/gameflow.json5");
		string before = File.ReadAllText(gameflow);
		ImageSlot slot = Slot(project, "legal-screen");

		CollectionAssert.Contains(slot.Rules.AcceptedExtensions.ToArray(), ".tga");
		CollectionAssert.DoesNotContain(slot.Rules.NativeExtensions.ToArray(), ".tga");

		ImageChange change = await UseAsync(project, "legal-screen", "mine.tga", TestImages.Tga(TestImages.Gradient(200, 120, blue: 44), 32, rle: true));

		Assert.AreEqual("legal.png", change.ReferenceName, "A TGA is stored as the type that the slot converts to, and the name follows.");
		Assert.AreEqual(ImageFileFormat.Png, ImageDecoder.Sniff(Bytes(GameWorkspace.Engine(project, "data/images/legal.png"))));
		Assert.AreEqual(before.Replace("\"legal.webp\"", "\"legal.png\""), File.ReadAllText(gameflow));
		Assert.AreEqual(new ImageSize(200, 120), (await ReadAsync(project, "legal-screen")).Info?.Size);
	}

	[TestMethod]
	public async Task ATgaForTheLoadingScreenOfAClassicEngineBecomesA24BitBitmap()
	{
		Project project = Game.CreateProject(EngineIds.Trng);

		_ = await UseAsync(project, "loading-screen", "mine.tga", TestImages.Tga(TestImages.Gradient(64, 48), 24));

		byte[] written = Bytes(GameWorkspace.Engine(project, "load.bmp"));

		Assert.AreEqual(ImageFileFormat.Bitmap, ImageDecoder.Sniff(written));
		Assert.AreEqual(24, BitConverter.ToInt16(written, 28));
	}

	[TestMethod]
	public async Task ATgaForTheTombEngineScreensBecomesAPng()
	{
		Project project = Game.CreateProject(EngineIds.Ten);

		_ = await UseAsync(project, "loading-screen", "mine.tga", TestImages.Tga(TestImages.Gradient(64, 36), 24));
		ImageChange title = await UseAsync(project, "title-loading-screen", "main.tga", TestImages.Tga(TestImages.Gradient(64, 36), 24));

		Assert.AreEqual(ImageFileFormat.Png, ImageDecoder.Sniff(Bytes(GameWorkspace.Engine(project, "Screens/loading.png"))));
		Assert.AreEqual(@"Screens\main.png", title.ReferenceName);
	}

	[TestMethod]
	public async Task ATgaForTheLogoOfAClassicEngineIsFittedAndWrittenAsAPak()
	{
		Project project = Game.CreateProject(EngineIds.Trle);

		_ = await UseAsync(project, "title-logo", "logo.tga", TestImages.Tga(TestImages.Solid(512, 256, 200, 10, 10), 24));

		Assert.AreEqual(ImageSlotStatus.Custom, (await ReadAsync(project, "title-logo")).Status);
	}

	[TestMethod]
	public async Task ATgaThatIsCutShortIsAnUnreadableCandidate()
	{
		Project project = Game.CreateProject(EngineIds.Tr1x);
		byte[] tga = TestImages.Tga(TestImages.Gradient(40, 40));

		ImageCandidate candidate = await Store.CheckAsync(() => project, Slot(project, "legal-screen"), UserFile("broken.tga", tga[..(tga.Length / 2)]));

		Assert.IsTrue(candidate.IsUnreadable);
	}
}
