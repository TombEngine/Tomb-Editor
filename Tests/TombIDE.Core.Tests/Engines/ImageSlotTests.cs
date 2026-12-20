using System.IO.Compression;
using TombIDE.Core.Engines;
using TombIDE.Core.Tests.Support;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Engines;

/// <summary>
/// The image slots of the engines: what each engine offers, where the file is, what the game accepts and how it draws the picture.
/// </summary>
[TestClass]
public class ImageSlotTests
{
	private static readonly IEngineCatalog s_catalog = EngineCatalog.BuiltIn;

	private static ImageSlot Slot(string engine, string id)
		=> s_catalog.Get(engine).Images.Find(id) ?? throw new AssertFailedException("The engine " + engine + " has no slot " + id + ".");

	private static string[] Ids(string engine)
		=> [.. s_catalog.Get(engine).Images.Slots.Select(static slot => slot.Id)];

	[TestMethod]
	public void TheSlotsOfEveryEngineAreTheOnesOfTheDesign()
	{
		CollectionAssert.AreEqual(new[] { "loading-screen", "title-loading-screen", "intro-image", "title-logo" }, Ids(EngineIds.Ten));
		CollectionAssert.AreEqual(new[] { "loading-screen", "title-logo" }, Ids(EngineIds.Trle));
		CollectionAssert.AreEqual(new[] { "loading-screen", "title-logo" }, Ids(EngineIds.Trng));
		CollectionAssert.AreEqual(new[] { "loading-screen", "title-logo" }, Ids(EngineIds.Trngce));
		CollectionAssert.AreEqual(new[] { "legal-screen", "menu-image" }, Ids(EngineIds.Tr1x));
		CollectionAssert.AreEqual(new[] { "legal-screen", "menu-image" }, Ids(EngineIds.Tr2x));
		CollectionAssert.AreEqual(new[] { "legal-screen", "menu-image" }, Ids(EngineIds.Tr3x));
		Assert.AreEqual(0, s_catalog.Get(EngineIds.Tr2Main).Images.Slots.Count, "Existing projects only: no slot.");
		Assert.AreEqual(0, s_catalog.Get(EngineIds.Tomb3).Images.Slots.Count, "Existing projects only: no slot.");
	}

	[TestMethod]
	public void TheIdsAndTheLabelKeysOfAnEnginesSlotsAreDifferent()
	{
		foreach (EngineDefinition engine in s_catalog.Engines)
		{
			Assert.AreEqual(engine.Images.Slots.Count, engine.Images.Slots.Select(static slot => slot.Id).Distinct().Count(), engine.Id);
			Assert.AreEqual(engine.Images.Slots.Count, engine.Images.Slots.Select(static slot => slot.LabelKey).Distinct().Count(), engine.Id);
			Assert.IsTrue(engine.Images.Slots.All(static slot => slot.LabelKey.StartsWith("Game.Slot.", StringComparison.Ordinal)), engine.Id);
		}
	}

	[TestMethod]
	[DataRow(EngineIds.Trle)]
	[DataRow(EngineIds.Trng)]
	[DataRow(EngineIds.Trngce)]
	public void TheClassicEnginesHaveALoadingScreenThatIsStretchedAndALogoThatIsNot(string engine)
	{
		ImageSlot loading = Slot(engine, "loading-screen");
		ImageSlot logo = Slot(engine, "title-logo");

		Assert.AreEqual("load.bmp", ((FixedFileLocator)loading.Locator).Path);
		Assert.AreEqual(ScreenFit.Stretch, loading.Fit);
		Assert.IsTrue(loading.IsFullScreen);
		Assert.AreEqual(BlankKind.BlackPixel, loading.Blank);
		Assert.AreEqual(ImageConversion.Bitmap24, loading.Rules.ConvertTo);
		Assert.AreEqual(24, loading.Rules.BitmapDepth);
		Assert.AreEqual(0, loading.Rules.AllowedSizes.Count, "Any size.");
		Assert.IsNull(loading.ShapeVersions);
		Assert.IsFalse(loading.IsScriptReferenced);
		Assert.AreEqual(new TemplateFileDefault("Defaults/TR4 Resources/load.bmp"), loading.Default);

		var pak = (PakImageLocator)logo.Locator;

		Assert.AreEqual("data/uklogo.pak", pak.Path);
		Assert.AreEqual(512, pak.Width);
		Assert.AreEqual(256, pak.Height);
		Assert.AreEqual(ScreenFit.None, logo.Fit);
		Assert.IsFalse(logo.IsFullScreen);
		Assert.AreEqual(BlankKind.BlackImage, logo.Blank);
		Assert.AreEqual(AlphaRule.Binary, logo.Rules.Alpha);
		Assert.IsTrue(logo.Rules.BlackIsTransparent);
		Assert.IsTrue(logo.Rules.AllowsSize(512, 256));
		Assert.IsFalse(logo.Rules.AllowsSize(256, 128));
		CollectionAssert.AreEqual(new[] { ".bmp", ".png", ".tga" }, logo.Rules.AcceptedExtensions.ToArray());
		Assert.AreEqual(new TemplateFileDefault("Defaults/TR4 Resources/uklogo.pak"), logo.Default);
	}

	[TestMethod]
	[DataRow(EngineIds.Tr1x, "tr1", "Presets/TR1.zip", "legal.webp", "title.webp")]
	[DataRow(EngineIds.Tr2x, "tr2", "Presets/TR2X.zip", "legal_eu.webp", "title_eu.webp")]
	[DataRow(EngineIds.Tr3x, "tr3", "Presets/TR3X.zip", "legal_eu.webp", "title_eu.webp")]
	public void TheTrxGamesNameTheirPicturesInTheGameFlowOfBothLayouts(string engine, string game, string archive, string legal, string menu)
	{
		ImageSlot legalScreen = Slot(engine, "legal-screen");
		ImageSlot menuImage = Slot(engine, "menu-image");

		var legalLocator = (GameflowJsonPathLocator)legalScreen.Locator;
		var menuLocator = (GameflowJsonPathLocator)menuImage.Locator;

		Assert.AreEqual("title.sequence[type=display_picture,legal=true].path", legalLocator.JsonPath);
		Assert.AreEqual("main_menu_picture", menuLocator.JsonPath);

		// The layout of the engine packages that TombIDE ships: the game flow in cfg, the pictures in data/images.
		Assert.AreEqual(2, legalLocator.Layouts.Count);
		Assert.AreEqual("cfg/" + game + "/gameflow.json5", legalLocator.Layouts[0].GameflowFile);
		Assert.AreEqual("data/images", legalLocator.Layouts[0].WriteFolder);
		CollectionAssert.AreEqual(new[] { "data/images" }, legalLocator.Layouts[0].SearchFolders.ToArray());

		// The layout of the template in the engine's repository: the game flow and its own pictures in the folder of the game, then the shared ones.
		Assert.AreEqual("games/" + game + "-custom/gameflow.json5", legalLocator.Layouts[1].GameflowFile);
		Assert.AreEqual("games/" + game + "-custom/images", legalLocator.Layouts[1].WriteFolder);
		CollectionAssert.AreEqual(new[] { "games/" + game + "-custom/images", "data/images" }, legalLocator.Layouts[1].SearchFolders.ToArray());

		Assert.AreEqual(ScreenFit.Smart, legalScreen.Fit);
		Assert.AreEqual(ScreenFit.Smart, menuImage.Fit);
		Assert.AreEqual(BlankKind.None, legalScreen.Blank, "The game has no blank: players turn the legal screen off.");
		Assert.AreEqual(BlankKind.None, menuImage.Blank);
		Assert.IsFalse(legalScreen.MayBeNotSet);
		Assert.IsTrue(menuImage.MayBeNotSet, "Without a menu image the title level shows behind the menu.");
		Assert.AreEqual(new ArchiveEntryDefault(archive, "Engine/data/images/" + legal), legalScreen.Default);
		Assert.AreEqual(new ArchiveEntryDefault(archive, "Engine/data/images/" + menu), menuImage.Default);
		Assert.IsTrue(legalScreen.IsScriptReferenced);

		foreach (ImageSlot slot in new[] { legalScreen, menuImage })
		{
			Assert.AreEqual(ScreenShape.SixteenByNine, slot.ShapeVersions?.PictureShape, "The game ranks the picture itself as 16:9.");
			CollectionAssert.AreEqual(new[] { ScreenShape.FourByThree, ScreenShape.SixteenByTen }, slot.ShapeVersions?.Offered.ToArray());
			CollectionAssert.AreEqual(new[] { ".webp", ".png", ".jpg", ".jpeg", ".pcx", ".bmp" }, slot.Rules.NativeExtensions.ToArray());
			Assert.AreEqual(ImageConversion.Png, slot.Rules.ConvertTo);
			Assert.AreEqual(0, slot.Rules.AllowedSizes.Count, "The game keeps the shape of a picture, whatever its size.");
		}
	}

	[TestMethod]
	public void TheTombEngineFillsTheScreenWithFourPicturesThatTheScriptsAndTheFolderNameAndNothingKeepsVersions()
	{
		ImageSlot loading = Slot(EngineIds.Ten, "loading-screen");
		ImageSlot title = Slot(EngineIds.Ten, "title-loading-screen");
		ImageSlot intro = Slot(EngineIds.Ten, "intro-image");
		ImageSlot logo = Slot(EngineIds.Ten, "title-logo");

		Assert.AreEqual("Screens/loading.png", ((FixedFileLocator)loading.Locator).Path);
		Assert.AreEqual(new LuaLevelPropertyLocator("Gameflow.lua", "title", "loadScreenFile"), title.Locator);
		Assert.AreEqual(new LuaCallLocator("Gameflow.lua", "Flow.SetIntroImagePath"), intro.Locator);
		Assert.AreEqual("Textures/Logo.png", ((FixedFileLocator)logo.Locator).Path);

		foreach (ImageSlot slot in new[] { loading, title, intro })
		{
			Assert.AreEqual(ScreenFit.Cover, slot.Fit, slot.Id);
			Assert.IsNull(slot.ShapeVersions, slot.Id);
			Assert.AreEqual(ImageConversion.Png, slot.Rules.ConvertTo, slot.Id);
		}

		Assert.AreEqual(ScreenFit.None, logo.Fit);
		Assert.AreEqual(AlphaRule.Any, logo.Rules.Alpha, "The logo is drawn with full alpha.");
		Assert.AreEqual("Settings.lua", logo.ScriptLinkFile, "Open Settings.lua goes to the position, size and colour of the logo.");
		Assert.AreEqual("Gameflow.lua", title.ScriptLinkFile);
		Assert.AreEqual("Gameflow.lua", intro.ScriptLinkFile);

		// The template names an intro image that no package ships: the slot says so and does not count it as a problem.
		Assert.IsNull(intro.Default);
		Assert.IsTrue(intro.MissingFileIsInformation);
		Assert.IsTrue(intro.MayBeNotSet);
		Assert.IsFalse(title.MissingFileIsInformation);

		// A PNG or a JPG is kept where a script names the file (the name follows), and the file whose name is fixed is a PNG.
		CollectionAssert.AreEqual(new[] { ".png", ".jpg", ".jpeg" }, title.Rules.NativeExtensions.ToArray());
		CollectionAssert.AreEqual(new[] { ".png" }, loading.Rules.NativeExtensions.ToArray());
		CollectionAssert.AreEqual(new[] { ".png" }, logo.Rules.NativeExtensions.ToArray());

		// The title screen background (Flow.SetTitleScreenImagePath) is not read by the engine: no slot.
		Assert.IsFalse(s_catalog.Get(EngineIds.Ten).Images.Slots.Any(static slot => slot.Locator is LuaCallLocator { Function: "Flow.SetTitleScreenImagePath" }));
	}

	[TestMethod]
	public void OnlyTheTrxGamesHaveVersionsForOtherScreenShapes()
	{
		foreach (EngineDefinition engine in s_catalog.Engines)
		{
			bool expected = engine.Trx is not null;

			foreach (ImageSlot slot in engine.Images.Slots)
				Assert.AreEqual(expected, slot.ShapeVersions is not null, engine.Id + " " + slot.Id);
		}
	}

	[TestMethod]
	public void TheSlotsThatAreNotFullScreenAreTheLogosOnly()
	{
		foreach (EngineDefinition engine in s_catalog.Engines)
		{
			foreach (ImageSlot slot in engine.Images.Slots)
				Assert.AreEqual(slot.Id != "title-logo", slot.IsFullScreen, engine.Id + " " + slot.Id);
		}
	}

	[TestMethod]
	public void EveryPictureThatAPackageShipsIsInTheBundledTemplates()
	{
		string templates = RepositoryResources.TemplatesDirectory;
		int checkedDefaults = 0;

		foreach (EngineDefinition engine in s_catalog.Engines)
		{
			foreach (ImageSlot slot in engine.Images.Slots.Where(static slot => slot.Default is not null))
			{
				switch (slot.Default)
				{
					case TemplateFileDefault file:
						Assert.IsTrue(File.Exists(Path.Combine(templates, file.Path)), engine.Id + " " + slot.Id + ": " + file.Path);
						break;

					case ArchiveEntryDefault entry:
						using (ZipArchive archive = ZipFile.OpenRead(Path.Combine(templates, entry.Archive)))
							Assert.IsNotNull(archive.GetEntry(entry.Entry), engine.Id + " " + slot.Id + ": " + entry.Entry);

						break;
				}

				checkedDefaults++;
			}
		}

		Assert.AreEqual(2 + 2 + 2 + 6 + 3, checkedDefaults, "TRLE, TRNG and its community edition: two each; TR1X, TR2X and TR3X: two each; the Tomb Engine: three.");
	}

	[TestMethod]
	public void TheNameOfAnArchiveEntryIsItsFileName()
		=> Assert.AreEqual("legal_eu.webp", new ArchiveEntryDefault("Presets/TR2X.zip", "Engine/data/images/legal_eu.webp").FileName);

	[TestMethod]
	public void TheEnginesWithoutSlotsFindNoSlot()
	{
		Assert.IsNull(s_catalog.Get(EngineIds.Tr2Main).Images.Find("loading-screen"));
		Assert.IsNull(EngineImages.None.Find("title-logo"));
	}

	[TestMethod]
	[DataRow("4x3", 4, 3)]
	[DataRow("16x10", 16, 10)]
	[DataRow("5X4", 5, 4)]
	public void AFolderNamedAfterAShapeIsAShape(string name, int width, int height)
	{
		Assert.IsTrue(ScreenShape.TryParseFolder(name, out ScreenShape? shape));
		Assert.AreEqual(new ScreenShape(width, height), shape);
	}

	[TestMethod]
	[DataRow("images")]
	[DataRow("x3")]
	[DataRow("4x")]
	[DataRow("0x3")]
	[DataRow("4x-3")]
	[DataRow("4x3x2")]
	[DataRow("")]
	public void AnythingElseIsNotAShape(string name)
		=> Assert.IsFalse(ScreenShape.TryParseFolder(name, out _));

	[TestMethod]
	public void TheStandardShapesHaveTheirNamesAndRatios()
	{
		CollectionAssert.AreEqual(new[] { "4:3", "16:10", "16:9", "21:9" }, ScreenShape.Standard.Select(static shape => shape.Name).ToArray());
		CollectionAssert.AreEqual(new[] { "4x3", "16x10", "16x9", "21x9" }, ScreenShape.Standard.Select(static shape => shape.FolderName).ToArray());
		Assert.AreEqual(16d / 9d, ScreenShape.SixteenByNine.Ratio, 1e-9);
	}
}
