namespace TombIDE.Core.Engines;

/// <summary>
/// The image slots of the built-in engines (plan step 8.2a, table U10 of the Game page design). The facts about a game's behaviour with screen shapes come from the engines' documentation
/// and their public sources, which were read for behaviour only; the rules of the classic engines are the ones of the old Utilities page (the engines have no public source).
/// </summary>
internal static class EngineImageSlots
{
	// Every picture format that the TRX games read (the game also reads PCX and BMP).
	private static readonly string[] s_trxExtensions = [".webp", ".png", ".jpg", ".jpeg", ".pcx", ".bmp"];

	// A TGA file is read and always converted, so it is accepted and never native.
	private static readonly string[] s_trxAcceptedExtensions = [.. s_trxExtensions, ".tga"];

	// What the user may choose for a picture that a Tomb Engine file or script names; a BMP or WEBP is converted to PNG.
	private static readonly string[] s_tenAcceptedExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".webp", ".tga"];

	private const string TenResources = "Shared/TEN Resources.zip";

	private const string ScriptFileGameflow = "Gameflow.lua";
	private const string ScriptFileTrxGameflow = "gameflow.json5";

	/// <summary>The slots of the classic engines (TRLE and TRNG): the loading screen and the logo.</summary>
	public static EngineImages Classic() => new()
	{
		Slots =
		[
			new ImageSlot
			{
				Id = "loading-screen",
				LabelKey = "Game.Slot.LoadingScreen",
				Locator = new FixedFileLocator("load.bmp"),
				Rules = new()
				{
					NativeExtensions = [".bmp"],
					AcceptedExtensions = [".bmp", ".png", ".jpg", ".jpeg", ".tga"],
					ConvertTo = ImageConversion.Bitmap24,
					BitmapDepth = 24
				},
				Blank = BlankKind.BlackPixel,
				Default = new TemplateFileDefault("Defaults/TR4 Resources/load.bmp"),
				Fit = ScreenFit.Stretch
			},
			new ImageSlot
			{
				Id = "title-logo",
				LabelKey = "Game.Slot.TitleLogo",
				Locator = new PakImageLocator("data/uklogo.pak", 512, 256),
				Rules = new()
				{
					AcceptedExtensions = [".bmp", ".png", ".tga"],
					AllowedSizes = [new ImageSize(512, 256)],
					Alpha = AlphaRule.Binary,
					BlackIsTransparent = true
				},
				Blank = BlankKind.BlackImage,
				Default = new TemplateFileDefault("Defaults/TR4 Resources/uklogo.pak")
			}
		]
	};

	/// <summary>
	/// The slots of a TRX game: the legal screen and the menu image, which the game flow names.
	/// </summary>
	/// <param name="game">The folder name of the game (<c>tr1</c>): the game flow is in <c>cfg/&lt;game&gt;</c>, or in <c>games/&lt;game&gt;-custom</c> in the layout of the TRX template.</param>
	/// <param name="package">The package of the engine, relative to the templates folder.</param>
	/// <param name="legalFile">The legal screen in the package (a file name in <c>Engine/data/images</c>).</param>
	/// <param name="menuFile">The menu image in the package.</param>
	/// <returns>The slots.</returns>
	public static EngineImages Trx(string game, string package, string legalFile, string menuFile)
	{
		GameflowLayout[] layouts =
		[
			new("cfg/" + game + "/gameflow.json5", "data/images", ["data/images"]),
			new("games/" + game + "-custom/gameflow.json5", "games/" + game + "-custom/images", ["games/" + game + "-custom/images", "data/images"])
		];

		// The game counts a picture of its own as 16:9 when it picks among the versions, and the page offers the two shapes that the TRX template names.
		var versions = new ShapeVersionRules(ScreenShape.SixteenByNine, [ScreenShape.FourByThree, ScreenShape.SixteenByTen]);

		ImageRules rules = new()
		{
			NativeExtensions = s_trxExtensions,
			AcceptedExtensions = s_trxAcceptedExtensions,
			ConvertTo = ImageConversion.Png
		};

		return new()
		{
			Slots =
			[
				new ImageSlot
				{
					Id = "legal-screen",
					LabelKey = "Game.Slot.LegalScreen",
					Locator = new GameflowJsonPathLocator("title.sequence[type=display_picture,legal=true].path", layouts),
					Rules = rules,
					Default = new ArchiveEntryDefault(package, "Engine/data/images/" + legalFile),
					Fit = ScreenFit.Smart,
					ShapeVersions = versions,
					ScriptLinkFile = ScriptFileTrxGameflow
				},
				new ImageSlot
				{
					Id = "menu-image",
					LabelKey = "Game.Slot.MenuImage",
					Locator = new GameflowJsonPathLocator("main_menu_picture", layouts),
					Rules = rules,
					Default = new ArchiveEntryDefault(package, "Engine/data/images/" + menuFile),
					Fit = ScreenFit.Smart,
					ShapeVersions = versions,
					MayBeNotSet = true,
					ScriptLinkFile = ScriptFileTrxGameflow
				}
			]
		};
	}

	/// <summary>The slots of the Tomb Engine: three full-screen pictures and the logo of the title.</summary>
	public static EngineImages TombEngine() => new()
	{
		Slots =
		[
			new ImageSlot
			{
				Id = "loading-screen",
				LabelKey = "Game.Slot.LoadingScreen",
				Locator = new FixedFileLocator("Screens/loading.png"),
				Rules = new() { NativeExtensions = [".png"], AcceptedExtensions = s_tenAcceptedExtensions, ConvertTo = ImageConversion.Png },
				Default = new ArchiveEntryDefault(TenResources, "Engine/Screens/loading.png"),
				Fit = ScreenFit.Cover
			},
			new ImageSlot
			{
				Id = "title-loading-screen",
				LabelKey = "Game.Slot.TitleLoadingScreen",
				Locator = new LuaLevelPropertyLocator(ScriptFileGameflow, "title", "loadScreenFile"),
				Rules = ScriptNamedRules(),
				Default = new ArchiveEntryDefault(TenResources, "Engine/Screens/main.png"),
				Fit = ScreenFit.Cover,
				ScriptLinkFile = ScriptFileGameflow
			},
			new ImageSlot
			{
				Id = "intro-image",
				LabelKey = "Game.Slot.IntroImage",
				Locator = new LuaCallLocator(ScriptFileGameflow, "Flow.SetIntroImagePath"),
				Rules = ScriptNamedRules(),
				Fit = ScreenFit.Cover,
				MayBeNotSet = true,
				MissingFileIsInformation = true,
				NewReferenceStem = "Screens\\intro",
				ScriptLinkFile = ScriptFileGameflow
			},
			new ImageSlot
			{
				Id = "title-logo",
				LabelKey = "Game.Slot.TitleLogo",
				Locator = new FixedFileLocator("Textures/Logo.png"),
				Rules = new() { NativeExtensions = [".png"], AcceptedExtensions = s_tenAcceptedExtensions, ConvertTo = ImageConversion.Png },
				Default = new ArchiveEntryDefault(TenResources, "Engine/Textures/Logo.png"),
				ScriptLinkFile = "Settings.lua"
			}
		]
	};

	// A picture that a script names: the game reads a PNG or a JPG, so those are kept, and the name in the script follows the type.
	private static ImageRules ScriptNamedRules() => new()
	{
		NativeExtensions = [".png", ".jpg", ".jpeg"],
		AcceptedExtensions = s_tenAcceptedExtensions,
		ConvertTo = ImageConversion.Png
	};
}
