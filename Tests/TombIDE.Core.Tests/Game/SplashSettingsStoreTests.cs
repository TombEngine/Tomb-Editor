using System.Xml.Linq;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The settings of the splash screen, <c>splash.xml</c> (plan step 8.2c, decisions Q8, Q10 and Q11): the element names and the spellings of the values are the launcher's, the values are
/// brought into their ranges, and a save is atomic, in place and skipped when it would change nothing.
/// </summary>
[TestClass]
public class SplashSettingsStoreTests
{
	private readonly SplashSettingsStore _store = new();

	private FixtureWorkspace _workspace = null!;
	private ProjectSessionManager _manager = null!;

	[TestInitialize]
	public void Create()
	{
		_workspace = new FixtureWorkspace();
		_manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), new ProjectLockService(), new ProjectDocumentWriter(EngineCatalog.BuiltIn));
	}

	[TestCleanup]
	public void Delete()
	{
		_manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
		_workspace.Dispose();
	}

	private (Project Project, FixtureProject Fixture) CreateProject(FixtureOptions? options = null, string name = "Splash Project")
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trng, options ?? new FixtureOptions { WithExternalLevel = false }, name);

		return (Documents.ProjectOf(fixture), fixture);
	}

	private static string FileOf(FixtureProject fixture)
		=> fixture.Absolute("Engine/splash.xml");

	private static string TemplateText()
		=> File.ReadAllText(Path.Combine(RepositoryResources.TemplatesDirectory, "Shared", "splash.xml"));

	[TestMethod]
	public void TheFileThatEveryNewProjectGetsIsTheDefaultSettings()
		=> Assert.AreEqual(SplashSettings.Default, SplashSettingsStore.Parse(TemplateText()));

	[TestMethod]
	public void TheDefaultsAreTheOnesOfTheDesign()
	{
		SplashSettings settings = SplashSettings.Default;

		Assert.AreEqual(SplashAccent.AcrylicBlur, settings.WindowAccent);
		Assert.AreEqual(SplashGradientFlow.TopToBottom, settings.TopBar.Flow);
		Assert.AreEqual("#404040", settings.TopBar.StartColor.ToHtml());
		Assert.AreEqual("#202020", settings.TopBar.EndColor.ToHtml());
		Assert.AreEqual(192, settings.TopBar.StartAlpha);
		Assert.AreEqual(192, settings.TopBar.EndAlpha);
		Assert.AreEqual(settings.TopBar, settings.BottomBar);
		Assert.AreEqual(SplashColor.White, settings.FontColor);
		Assert.AreEqual(1500, settings.DisplayTimeMilliseconds);
		CollectionAssert.AreEqual(new[] { SplashAccent.None, SplashAccent.AcrylicBlur }, SplashSettings.OfferedAccents.ToArray());
	}

	[TestMethod]
	public void EveryValueOfAFileIsRead()
	{
		const string text = """
			<?xml version="1.0"?>
			<Configuration>
				<WindowAccent>DISABLED</WindowAccent>
				<TopBar_GradientFlow>LeftToRight</TopBar_GradientFlow>
				<TopBar_GradientStartColor>#102030</TopBar_GradientStartColor>
				<TopBar_GradientStartAlpha>10</TopBar_GradientStartAlpha>
				<TopBar_GradientEndColor>#abc</TopBar_GradientEndColor>
				<TopBar_GradientEndAlpha>20</TopBar_GradientEndAlpha>
				<BottomBar_GradientFlow>BottomToTop</BottomBar_GradientFlow>
				<BottomBar_GradientStartColor>Red</BottomBar_GradientStartColor>
				<BottomBar_GradientStartAlpha>30</BottomBar_GradientStartAlpha>
				<BottomBar_GradientEndColor>#FF0000</BottomBar_GradientEndColor>
				<BottomBar_GradientEndAlpha>40</BottomBar_GradientEndAlpha>
				<FontColor>#00ff80</FontColor>
				<DisplayTimeMilliseconds>3200</DisplayTimeMilliseconds>
			</Configuration>
			""";

		SplashSettings settings = SplashSettingsStore.Parse(text);

		Assert.AreEqual(SplashAccent.None, settings.WindowAccent);
		Assert.AreEqual(new SplashBar(SplashGradientFlow.LeftToRight, new SplashColor(0x10, 0x20, 0x30), 10, new SplashColor(0xAA, 0xBB, 0xCC), 20), settings.TopBar);
		Assert.AreEqual(new SplashBar(SplashGradientFlow.BottomToTop, new SplashColor(255, 0, 0), 30, new SplashColor(255, 0, 0), 40), settings.BottomBar);
		Assert.AreEqual(new SplashColor(0, 255, 128), settings.FontColor);
		Assert.AreEqual(3200, settings.DisplayTimeMilliseconds);
	}

	[TestMethod]
	[DataRow("ENABLE_GRADIENT", SplashAccent.Gradient)]
	[DataRow("ENABLE_TRANSPARENTGRADIENT", SplashAccent.TransparentGradient)]
	[DataRow("ENABLE_BLURBEHIND", SplashAccent.BlurBehind)]
	[DataRow("ENABLE_ACRYLICBLURBEHIND", SplashAccent.AcrylicBlur)]
	[DataRow("INVALID_STATE", SplashAccent.Invalid)]
	[DataRow("enable_acrylicblurbehind", SplashAccent.AcrylicBlur)]
	[DataRow("something else", SplashAccent.AcrylicBlur)]
	public void TheAccentIsReadByItsSpellingInTheFile(string spelling, SplashAccent expected)
		=> Assert.AreEqual(expected, SplashSettingsStore.Parse("<Configuration><WindowAccent>" + spelling + "</WindowAccent></Configuration>").WindowAccent);

	[TestMethod]
	public void ValuesOutOfTheirRangesAreBroughtIntoThem()
	{
		SplashSettings settings = SplashSettingsStore.Parse("<Configuration><TopBar_GradientStartAlpha>999</TopBar_GradientStartAlpha><TopBar_GradientEndAlpha>-4</TopBar_GradientEndAlpha><BottomBar_GradientStartAlpha>256</BottomBar_GradientStartAlpha><DisplayTimeMilliseconds>100</DisplayTimeMilliseconds></Configuration>");

		Assert.AreEqual(255, settings.TopBar.StartAlpha);
		Assert.AreEqual(0, settings.TopBar.EndAlpha);
		Assert.AreEqual(255, settings.BottomBar.StartAlpha);
		Assert.AreEqual(1000, settings.DisplayTimeMilliseconds);
		Assert.AreEqual(5000, SplashSettingsStore.Parse("<Configuration><DisplayTimeMilliseconds>99999</DisplayTimeMilliseconds></Configuration>").DisplayTimeMilliseconds);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("not xml at all")]
	[DataRow("<Other><WindowAccent>DISABLED</WindowAccent></Other>")]
	[DataRow("<Configuration><WindowAccent>")]
	public void WhatIsNoSettingsFileGivesTheDefaults(string text)
		=> Assert.AreEqual(SplashSettings.Default, SplashSettingsStore.Parse(text));

	[TestMethod]
	public void AValueThatIsMissingOrNotOfItsKindIsTheDefaultOne()
	{
		SplashSettings settings = SplashSettingsStore.Parse("<Configuration><TopBar_GradientFlow>Sideways</TopBar_GradientFlow><TopBar_GradientStartColor>not a colour</TopBar_GradientStartColor><TopBar_GradientStartAlpha>many</TopBar_GradientStartAlpha><FontColor>#12</FontColor></Configuration>");

		Assert.AreEqual(SplashSettings.Default, settings);
	}

	[TestMethod]
	public void ANewFileHasTheElementsOfTheTemplateInTheirOrderAndTheirSpellings()
	{
		string text = SplashSettingsStore.Compose(null, SplashSettings.Default);
		XDocument document = XDocument.Parse(text);

		CollectionAssert.AreEqual(
			XDocument.Parse(TemplateText()).Root!.Elements().Select(static element => element.Name.LocalName).ToArray(),
			document.Root!.Elements().Select(static element => element.Name.LocalName).ToArray());
		StringAssert.StartsWith(text, "<?xml version=\"1.0\"?>\r\n<Configuration xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">\r\n\t<WindowAccent>ENABLE_ACRYLICBLURBEHIND</WindowAccent>\r\n");
		Assert.AreEqual(SplashSettings.Default, SplashSettingsStore.Parse(text));
		Assert.AreEqual("1500", document.Root.Element("DisplayTimeMilliseconds")?.Value);
	}

	[TestMethod]
	public void EverySettingRoundTripsThroughTheFileText()
	{
		var settings = new SplashSettings(
			SplashAccent.None,
			new SplashBar(SplashGradientFlow.RightToLeft, new SplashColor(1, 2, 3), 4, new SplashColor(250, 251, 252), 255),
			new SplashBar(SplashGradientFlow.LeftToRight, new SplashColor(9, 8, 7), 0, new SplashColor(70, 80, 90), 128),
			new SplashColor(200, 100, 50),
			4300);

		Assert.AreEqual(settings, SplashSettingsStore.Parse(SplashSettingsStore.Compose(null, settings)));
		Assert.AreEqual(settings, SplashSettingsStore.Parse(SplashSettingsStore.Compose(TemplateText(), settings)));
	}

	[TestMethod]
	public void AChangeInAFileThatIsThereKeepsEverythingElseAndTheSpellingOfAColourThatDidNotChange()
	{
		const string text = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<Configuration>\r\n\t<!-- Mine. -->\r\n\t<WindowAccent>DISABLED</WindowAccent>\r\n\t<FontColor>White</FontColor>\r\n\t<Extra>kept</Extra>\r\n</Configuration>\r\n";

		string composed = SplashSettingsStore.Compose(text, SplashSettings.Default with { WindowAccent = SplashAccent.None, DisplayTimeMilliseconds = 2000 });

		StringAssert.Contains(composed, "<?xml version=\"1.0\" encoding=\"utf-8\"?>");
		StringAssert.Contains(composed, "<!-- Mine. -->");
		StringAssert.Contains(composed, "<Extra>kept</Extra>");
		StringAssert.Contains(composed, "<FontColor>White</FontColor>");
		StringAssert.Contains(composed, "<WindowAccent>DISABLED</WindowAccent>");
		StringAssert.Contains(composed, "<DisplayTimeMilliseconds>2000</DisplayTimeMilliseconds>");
		StringAssert.Contains(composed, "<TopBar_GradientStartColor>#404040</TopBar_GradientStartColor>");
	}

	[TestMethod]
	public async Task AFileThatIsNotASettingsFileIsReportedAndNeverWrittenOver()
	{
		(Project project, FixtureProject fixture) = CreateProject();
		string file = FileOf(fixture);

		foreach (string content in new[] { "<Configuration><WindowAccent>DISABLED", "this is not xml at all", "<Settings><WindowAccent>DISABLED</WindowAccent></Settings>" })
		{
			File.WriteAllText(file, content);

			SplashSettingsRead read = await _store.ReadAsync(() => project);

			Assert.AreEqual(SplashFileStatus.Invalid, read.Status, content);
			Assert.IsFalse(read.CanWrite);
			Assert.AreEqual(SplashSettings.Default, read.Settings, "The page has the defaults to show.");

			Assert.AreEqual(SplashWriteResult.Refused, await _store.WriteAsync(() => project, SplashSettings.Default with { DisplayTimeMilliseconds = 3000 }), "The first edit does not replace the file.");
			Assert.AreEqual(content, File.ReadAllText(file), "The file is as the user left it.");
		}
	}

	[TestMethod]
	public async Task AFileThatAnotherProgramHoldsIsUnreadableAndIsLeftAlone()
	{
		(Project project, FixtureProject fixture) = CreateProject();
		string file = FileOf(fixture);

		File.WriteAllText(file, TemplateText());

		byte[] before = File.ReadAllBytes(file);

		using (var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			SplashSettingsRead read = await _store.ReadAsync(() => project);

			Assert.AreEqual(SplashFileStatus.Unreadable, read.Status);
			Assert.IsFalse(read.CanWrite);
			Assert.AreEqual(SplashWriteResult.Refused, await _store.WriteAsync(() => project, SplashSettings.Default with { DisplayTimeMilliseconds = 3000 }));
		}

		CollectionAssert.AreEqual(before, File.ReadAllBytes(file));
		Assert.AreEqual(SplashFileStatus.Read, (await _store.ReadAsync(() => project)).Status, "The file reads once the other program lets go.");
	}

	[TestMethod]
	public async Task AFileWithNothingInItIsAsGoodAsNoneAndTheFirstWriteFillsIt()
	{
		(Project project, FixtureProject fixture) = CreateProject();
		string file = FileOf(fixture);

		Assert.AreEqual(SplashFileStatus.Missing, (await _store.ReadAsync(() => project)).Status);

		File.WriteAllText(file, "  \r\n");

		SplashSettingsRead read = await _store.ReadAsync(() => project);

		Assert.AreEqual(SplashFileStatus.Missing, read.Status);
		Assert.IsTrue(read.CanWrite);
		Assert.AreEqual(SplashWriteResult.Written, await _store.WriteAsync(() => project, SplashSettings.Default with { DisplayTimeMilliseconds = 3000 }));
		Assert.AreEqual(SplashFileStatus.Read, (await _store.ReadAsync(() => project)).Status);
	}

	[TestMethod]
	public async Task AProjectWithoutAFileHasTheDefaultsAndTheFirstWriteMakesTheFile()
	{
		(Project project, FixtureProject fixture) = CreateProject();

		Assert.AreEqual(FileOf(fixture), _store.FindFile(project), ignoreCase: true);
		Assert.AreEqual(SplashSettings.Default, (await _store.ReadAsync(() => project)).Settings);
		Assert.IsFalse(File.Exists(FileOf(fixture)));

		SplashSettings changed = SplashSettings.Default with { DisplayTimeMilliseconds = 3000 };

		Assert.AreEqual(SplashWriteResult.Written, await _store.WriteAsync(() => project, changed));
		Assert.IsTrue(File.Exists(FileOf(fixture)));
		Assert.AreEqual(changed, (await _store.ReadAsync(() => project)).Settings);
		Assert.AreNotEqual(0xEF, File.ReadAllBytes(FileOf(fixture))[0], "No byte order mark.");
	}

	[TestMethod]
	public async Task AWriteThatWouldChangeNothingIsNotMade()
	{
		(Project project, FixtureProject fixture) = CreateProject();
		SplashSettings settings = SplashSettings.Default with { DisplayTimeMilliseconds = 2500 };

		Assert.AreEqual(SplashWriteResult.Written, await _store.WriteAsync(() => project, settings));

		DateTime written = File.GetLastWriteTimeUtc(FileOf(fixture));

		Thread.Sleep(30);

		Assert.AreEqual(SplashWriteResult.Unchanged, await _store.WriteAsync(() => project, settings));
		Assert.AreEqual(written, File.GetLastWriteTimeUtc(FileOf(fixture)));
	}

	[TestMethod]
	public async Task TheValuesAreBroughtIntoTheirRangesWhenTheyAreWritten()
	{
		(Project project, _) = CreateProject();

		_ = await _store.WriteAsync(() => project, SplashSettings.Default with { DisplayTimeMilliseconds = 90000, TopBar = SplashBar.Default with { StartAlpha = 400 } });

		SplashSettings read = (await _store.ReadAsync(() => project)).Settings;

		Assert.AreEqual(5000, read.DisplayTimeMilliseconds);
		Assert.AreEqual(255, read.TopBar.StartAlpha);
	}

	[TestMethod]
	public async Task ManyWritesAtTheSameTimeLeaveOneWholeFileWithOneOfTheValues()
	{
		(Project project, FixtureProject fixture) = CreateProject();

		Task[] writes = [.. Enumerable.Range(0, 20).Select(index => _store.WriteAsync(() => project, SplashSettings.Default with { DisplayTimeMilliseconds = 1000 + index * 100 }))];

		await Task.WhenAll(writes);

		SplashSettings read = (await _store.ReadAsync(() => project)).Settings;

		Assert.IsTrue(read.DisplayTimeMilliseconds is >= 1000 and <= 2900 && read.DisplayTimeMilliseconds % 100 == 0);
		Assert.AreEqual(1, Directory.GetFiles(fixture.Absolute("Engine"), "splash*").Length, "No staged file stays behind.");
		_ = XDocument.Load(FileOf(fixture));
	}

	[TestMethod]
	public async Task TheLegacyStructureHasNoSplashScreen()
	{
		(Project project, _) = CreateProject(new FixtureOptions { LegacyStructure = true, WithExternalLevel = false });

		Assert.IsNull(_store.FindFile(project));
		Assert.AreEqual(SplashSettings.Default, (await _store.ReadAsync(() => project)).Settings);
		Assert.AreEqual(SplashWriteResult.Unchanged, await _store.WriteAsync(() => project, SplashSettings.Default with { DisplayTimeMilliseconds = 2000 }));
		Assert.IsFalse(SplashPicture.IsSupported(project));
	}

	[TestMethod]
	public async Task AWriteThatLookedAtTheProjectBeforeARenameOfItsFolderGoesToTheRenamedFolder()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trng, new FixtureOptions { WithExternalLevel = false }, "Before Rename");
		SessionOpenResult opened = await _manager.OpenAsync(fixture.TrprojPath);
		ProjectSession session = opened.Session ?? throw new AssertFailedException("The project did not open: " + opened.Status);
		Project stale = session.Project;

		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: true);

		_ = await _store.WriteAsync(() => session.Project, SplashSettings.Default with { DisplayTimeMilliseconds = 2200 });

		Assert.IsFalse(Directory.Exists(stale.Root), "The write did not bring the old folder back.");
		Assert.AreEqual(2200, (await _store.ReadAsync(() => session.Project)).Settings.DisplayTimeMilliseconds);
	}

	[TestMethod]
	public async Task RestoringTheDefaultsIsAWriteOfThemAndTheOldSettingsAreTheUndo()
	{
		(Project project, _) = CreateProject();
		SplashSettings custom = SplashSettings.Default with { WindowAccent = SplashAccent.None, FontColor = new SplashColor(1, 2, 3) };

		_ = await _store.WriteAsync(() => project, custom);

		SplashSettings before = (await _store.ReadAsync(() => project)).Settings;

		_ = await _store.WriteAsync(() => project, SplashSettings.Default);

		Assert.AreEqual(SplashSettings.Default, (await _store.ReadAsync(() => project)).Settings);

		_ = await _store.WriteAsync(() => project, before);

		Assert.AreEqual(custom, (await _store.ReadAsync(() => project)).Settings);
	}

	[TestMethod]
	[DataRow("#FF8000", 255, 128, 0)]
	[DataRow("#f80", 255, 136, 0)]
	[DataRow("White", 255, 255, 255)]
	[DataRow("black", 0, 0, 0)]
	[DataRow("  #010203  ", 1, 2, 3)]
	public void AColourIsReadInTheFormsOfAnHtmlColour(string text, int red, int green, int blue)
	{
		Assert.IsTrue(SplashColor.TryParse(text, out SplashColor color));
		Assert.AreEqual(new SplashColor((byte)red, (byte)green, (byte)blue), color);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("#")]
	[DataRow("#12")]
	[DataRow("#GGGGGG")]
	[DataRow("nothing like a colour")]
	[DataRow("ControlText")]
	[DataRow("Transparent")]
	public void WhatIsNotAColourIsRefused(string text)
		=> Assert.IsFalse(SplashColor.TryParse(text, out _));

	[TestMethod]
	[DataRow("White", 255, 255, 255)]
	[DataRow("WHITE", 255, 255, 255)]
	[DataRow("rebeccapurple", 0, 0, 0)]
	[DataRow("DarkSlateGray", 0x2F, 0x4F, 0x4F)]
	[DataRow("Gray", 128, 128, 128)]
	[DataRow("Grey", 128, 128, 128)]
	[DataRow("Lime", 0, 255, 0)]
	[DataRow("Green", 0, 128, 0)]
	[DataRow("Navy", 0, 0, 128)]
	[DataRow("YellowGreen", 0x9A, 0xCD, 0x32)]
	public void ANamedColourIsReadWithoutRegardToCase(string name, int red, int green, int blue)
	{
		bool known = SplashColor.TryParse(name, out SplashColor color);

		if (name == "rebeccapurple")
		{
			Assert.IsFalse(known, "A name that the old colour translator did not know is not one.");

			return;
		}

		Assert.IsTrue(known);
		Assert.AreEqual(new SplashColor((byte)red, (byte)green, (byte)blue), color);
	}

	[TestMethod]
	public void TheSixteenBasicHtmlNamesAreInTheTable()
	{
		string[] names = ["Aqua", "Black", "Blue", "Fuchsia", "Gray", "Green", "Lime", "Maroon", "Navy", "Olive", "Purple", "Red", "Silver", "Teal", "White", "Yellow"];

		foreach (string name in names)
			Assert.IsTrue(SplashColor.TryParse(name, out _), name);

		Assert.IsTrue(SplashColor.TryParse("#FF0000", out SplashColor hex) && SplashColor.TryParse("red", out SplashColor named) && hex == named);
	}

	[TestMethod]
	public void AColourIsWrittenAsSixHexDigits()
		=> Assert.AreEqual("#0A0B0C", new SplashColor(10, 11, 12).ToHtml());
}
