using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.TextFiles;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Tests.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting;
using TombLib.Scripting.Resources;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The file encodings (plan T47a): strict UTF-8 first and then Windows-1252, each file keeps its detected format when it is saved, a new
/// game script is Windows-1252, a character a file cannot store is asked about first, and the status bar item reopens and saves with an encoding.
/// </summary>
[TestClass]
public class EncodingTests
{
	// "cafe", u umlaut, euro sign and a line break, as Windows-1252 bytes: 0xE9, 0xFC, 0x80.
	private static readonly byte[] s_accented = [0x63, 0x61, 0x66, 0xE9, 0x20, 0xFC, 0x20, 0x80, 0x0D, 0x0A, 0x6F, 0x6B, 0x0D, 0x0A];

	private static string PathIn(StudioHarness studio, string name)
		=> Path.Combine(studio.Root, name);

	private static async Task<EditorTab> OpenAsync(StudioHarness studio, string path)
		=> (await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(path))!;

	private static void InsertAtStart(EditorTab tab, string text)
		=> DocumentSession.GetView(tab)!.Editor.Document.Insert(0, text);

	private static byte[] Prefixed(byte[] prefix, byte[] original)
		=> [.. prefix, .. original];

	[TestMethod]
	public void AWindows1252FileWithAccentedLetters_IsDecodedAndRoundTripsByteIdentical() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		string path = PathIn(studio, "Accents.txt");

		await File.WriteAllBytesAsync(path, s_accented);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = await OpenAsync(studio, path);
		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();

		Assert.IsTrue(encodings.TryGetFormat(tab.DocumentUri, out TextFileFormat format));
		Assert.AreEqual(TextEncoding.Windows1252, format.Encoding);
		Assert.IsFalse(format.HasBom);
		Assert.AreEqual(LineTerminatorStyle.CrLf, format.LineTerminatorStyle);
		Assert.AreEqual("caf\u00E9 \u00FC \u20AC\r\nok\r\n", DocumentSession.GetView(tab)!.Editor.Text, "The letters are not destroyed on open, as the old studio did.");

		// Saved unchanged, nothing is written; saved after an edit, only the edit differs: every accented byte is kept as it was.
		Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded);
		CollectionAssert.AreEqual(s_accented, File.ReadAllBytes(path));

		InsertAtStart(tab, "x");

		Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded);
		CollectionAssert.AreEqual(Prefixed([0x78], s_accented), File.ReadAllBytes(path));
	});

	[TestMethod]
	public void AUtf8FileWithABom_KeepsItsBom_AndAFileWithoutOne_KeepsLackingIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		byte[] bomBytes = [0xEF, 0xBB, 0xBF, 0x63, 0x61, 0x66, 0xC3, 0xA9, 0x0D, 0x0A];
		byte[] plainBytes = [0x63, 0x61, 0x66, 0xC3, 0xA9, 0x0D, 0x0A];

		await File.WriteAllBytesAsync(PathIn(studio, "Bom.txt"), bomBytes);
		await File.WriteAllBytesAsync(PathIn(studio, "Plain.txt"), plainBytes);

		EditorTab withBom = await OpenAsync(studio, PathIn(studio, "Bom.txt"));
		EditorTab plain = await OpenAsync(studio, PathIn(studio, "Plain.txt"));

		Assert.AreEqual("caf\u00E9\r\n", DocumentSession.GetView(withBom)!.Editor.Text);
		Assert.AreEqual("caf\u00E9\r\n", DocumentSession.GetView(plain)!.Editor.Text);

		InsertAtStart(withBom, "x");
		InsertAtStart(plain, "x");

		Assert.IsTrue((await documents.SaveAsync(withBom.DocumentUri)).Succeeded);
		Assert.IsTrue((await documents.SaveAsync(plain.DocumentUri)).Succeeded);

		CollectionAssert.AreEqual(Prefixed([0xEF, 0xBB, 0xBF, 0x78], bomBytes[3..]), File.ReadAllBytes(PathIn(studio, "Bom.txt")), "The byte-order mark is kept.");
		CollectionAssert.AreEqual(Prefixed([0x78], plainBytes), File.ReadAllBytes(PathIn(studio, "Plain.txt")), "No byte-order mark appears.");
	});

	[TestMethod]
	public void TheLineTerminatorsOfAFileAreKept() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		await File.WriteAllBytesAsync(PathIn(studio, "Lf.txt"), [0x61, 0x0A, 0x62, 0x0A]);
		await File.WriteAllBytesAsync(PathIn(studio, "Crlf.txt"), [0x61, 0x0D, 0x0A, 0x62, 0x0D, 0x0A]);

		EditorTab lf = await OpenAsync(studio, PathIn(studio, "Lf.txt"));
		EditorTab crlf = await OpenAsync(studio, PathIn(studio, "Crlf.txt"));

		InsertAtStart(lf, "x");
		InsertAtStart(crlf, "x");

		Assert.IsTrue((await documents.SaveAsync(lf.DocumentUri)).Succeeded);
		Assert.IsTrue((await documents.SaveAsync(crlf.DocumentUri)).Succeeded);

		CollectionAssert.AreEqual(new byte[] { 0x78, 0x61, 0x0A, 0x62, 0x0A }, File.ReadAllBytes(PathIn(studio, "Lf.txt")));
		CollectionAssert.AreEqual(new byte[] { 0x78, 0x61, 0x0D, 0x0A, 0x62, 0x0D, 0x0A }, File.ReadAllBytes(PathIn(studio, "Crlf.txt")));
	});

	[DataTestMethod]
	[DataRow(TRVersion.Game.TR4, "Script.txt", true)]
	[DataRow(TRVersion.Game.TRNG, "Script.txt", true)]
	[DataRow(TRVersion.Game.TR2, "Script.txt", true)]
	[DataRow(TRVersion.Game.TR3, "Script.txt", true)]
	[DataRow(TRVersion.Game.TombEngine, "Gameflow.lua", false)]
	[DataRow(TRVersion.Game.TR1X, "gameflow.json5", false)]
	public void ANewFile_IsWindows1252NoBomCrlfForIrisScriptAndGameFlow_AndUtf8ForTheRest(TRVersion.Game game, string file, bool isGameScript)
	{
		var factory = new ScriptWorkspaceFactory(ScriptEngineProfileCatalog.CreateBundled(), new ScriptResourceLocator(AppContext.BaseDirectory));
		string root = Path.Combine(Path.GetTempPath(), "studio-format", "project");
		ScriptWorkspace workspace = factory.Create(new FakeProjectSource { GameVersion = game, ProjectRoot = root, ScriptFolder = Path.Combine(root, "Script"), EngineFolder = Path.Combine(root, "Engine") });
		var policy = new NewFileFormatPolicy(workspace, new DocumentIdentityPolicy());

		TextFileFormat format = policy.For(Path.Combine(root, "Script", file));

		Assert.AreEqual(isGameScript ? TextEncoding.Windows1252 : TextEncoding.Utf8, format.Encoding);
		Assert.IsFalse(format.HasBom);
		Assert.AreEqual(LineTerminatorStyle.CrLf, format.LineTerminatorStyle);
	}

	[TestMethod]
	public void ANewScriptFileOfTheProject_IsCreatedAsWindows1252() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();

		// The harness project is a TR4 project: a .txt below the script folder belongs to the IrisScript language.
		EditorTab created = (await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "New.txt")))!;

		Assert.IsTrue(encodings.TryGetFormat(created.DocumentUri, out TextFileFormat format));
		Assert.AreEqual(TextEncoding.Windows1252, format.Encoding);

		InsertAtStart(created, "caf\u00E9\r\n");

		Assert.IsTrue((await documents.SaveAsync(created.DocumentUri)).Succeeded);
		CollectionAssert.AreEqual(new byte[] { 0x63, 0x61, 0x66, 0xE9, 0x0D, 0x0A }, File.ReadAllBytes(Path.Combine(studio.ScriptFolder, "New.txt")));
	});

	[TestMethod]
	public void AnAsciiScriptFileOfTheGame_IsWindows1252_SoALaterAccentIsSavedTheWayTheGameReadsIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();
		string inScripts = Path.Combine(studio.ScriptFolder, "Plain.txt");
		string outside = PathIn(studio, "Outside.txt");

		await File.WriteAllBytesAsync(inScripts, [0x61, 0x0D, 0x0A]);
		await File.WriteAllBytesAsync(outside, [0x61, 0x0D, 0x0A]);

		EditorTab script = await OpenAsync(studio, inScripts);
		EditorTab other = await OpenAsync(studio, outside);

		// Strict UTF-8 first would take an ASCII file for UTF-8: a script file of the game is Windows-1252 (T47a), a file outside the script folder is not.
		Assert.IsTrue(encodings.TryGetFormat(script.DocumentUri, out TextFileFormat scriptFormat));
		Assert.IsTrue(encodings.TryGetFormat(other.DocumentUri, out TextFileFormat otherFormat));
		Assert.AreEqual(TextEncoding.Windows1252, scriptFormat.Encoding);
		Assert.AreEqual(TextEncoding.Utf8, otherFormat.Encoding);

		InsertAtStart(script, "caf\u00E9");
		Assert.IsTrue((await documents.SaveAsync(script.DocumentUri)).Succeeded);

		CollectionAssert.AreEqual(new byte[] { 0x63, 0x61, 0x66, 0xE9, 0x61, 0x0D, 0x0A }, File.ReadAllBytes(inScripts), "One byte for the accent, as the game reads it.");
	});

	[TestMethod]
	public void AnAsciiLuaFile_KeepsTheDefaultEncoding_NotWindows1252() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();
		string path = Path.Combine(studio.ScriptFolder, "plain.lua");

		await File.WriteAllBytesAsync(path, [0x78, 0x0D, 0x0A]);

		EditorTab tab = await OpenAsync(studio, path);

		Assert.IsTrue(encodings.TryGetFormat(tab.DocumentUri, out TextFileFormat format));
		Assert.AreEqual(TextEncoding.Utf8, format.Encoding, "The selector answers only for the script files of the game.");
	});

	[TestMethod]
	public void AnAsciiGameScript_RewrittenAsUtf8OnDisk_ReloadsAsUtf8_BecauseTheSelectorRunsAgain() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(new ScriptedMessageBox()));

		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();
		string path = Path.Combine(studio.ScriptFolder, "Rewritten.txt");

		await File.WriteAllBytesAsync(path, [0x61, 0x0D, 0x0A]);

		EditorTab tab = await OpenAsync(studio, path);
		var view = DocumentSession.GetView(tab)!;

		Assert.IsTrue(encodings.TryGetFormat(tab.DocumentUri, out TextFileFormat before));
		Assert.AreEqual(TextEncoding.Windows1252, before.Encoding);

		// Another program saves the file as UTF-8 with an accent: the bytes are no longer ASCII, so the default detection reads them.
		await File.WriteAllBytesAsync(path, [0x63, 0x61, 0x66, 0xC3, 0xA9, 0x0D, 0x0A]);

		await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == "caf\u00E9\r\n", "the editor follows the file and reads it as UTF-8");

		Assert.IsTrue(encodings.TryGetFormat(tab.DocumentUri, out TextFileFormat after));
		Assert.AreEqual(TextEncoding.Utf8, after.Encoding);
	});

	[TestMethod]
	public void AUtf8FileWithAccentsInTheScriptFolder_StaysUtf8() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		string path = Path.Combine(studio.ScriptFolder, "Utf8.txt");

		await File.WriteAllBytesAsync(path, [0x63, 0x61, 0x66, 0xC3, 0xA9, 0x0D, 0x0A]);

		EditorTab tab = await OpenAsync(studio, path);

		Assert.IsTrue(studio.Services.GetRequiredService<DocumentEncodingService>().TryGetFormat(tab.DocumentUri, out TextFileFormat format));
		Assert.AreEqual(TextEncoding.Utf8, format.Encoding, "Strict UTF-8 still comes first for a file that is not plain ASCII.");
		Assert.AreEqual("caf\u00E9" + "\r\n", DocumentSession.GetView(tab)!.Editor.Text);
	});

	[TestMethod]
	public void TheEncodingItemShowsTheFormatOfTheActiveTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		await File.WriteAllBytesAsync(PathIn(studio, "Accents.txt"), s_accented);
		await File.WriteAllBytesAsync(PathIn(studio, "Bom.txt"), [0xEF, 0xBB, 0xBF, 0x61, 0x0D, 0x0A]);

		var item = studio.Services.GetServices<IStatusBarContributor>().OfType<EncodingStatusContributor>().Single();

		_ = await OpenAsync(studio, PathIn(studio, "Accents.txt"));
		WpfTestHost.Flush();

		Assert.AreEqual(Visibility.Visible, item.Button.Visibility);
		Assert.AreEqual("Windows-1252", item.Button.Content);

		_ = await OpenAsync(studio, PathIn(studio, "Bom.txt"));
		WpfTestHost.Flush();

		Assert.AreEqual("UTF-8 with BOM", item.Button.Content);

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.Closer.CloseAllAsync();
		WpfTestHost.Flush();

		Assert.AreEqual(Visibility.Collapsed, item.Button.Visibility, "No tab is open: no encoding to show.");
	});

	[TestMethod]
	public void ReopenWithEncoding_ReadsTheFileAgain() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		await File.WriteAllBytesAsync(PathIn(studio, "Accents.txt"), s_accented);

		EditorTab tab = await OpenAsync(studio, PathIn(studio, "Accents.txt"));
		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();

		// 0xE9 is an e with an acute accent in Windows-1252 and the Cyrillic letter short i in Windows-1251.
		Assert.IsTrue(await encodings.ReopenAsync(tab.DocumentUri, TextEncoding.FromCodePage(1251)));

		Assert.IsTrue(encodings.TryGetFormat(tab.DocumentUri, out TextFileFormat format));
		Assert.AreEqual(TextEncoding.FromCodePage(1251), format.Encoding);
		Assert.IsTrue(DocumentSession.GetView(tab)!.Editor.Text.StartsWith("caf\u0439", StringComparison.Ordinal), DocumentSession.GetView(tab)!.Editor.Text);
		CollectionAssert.AreEqual(s_accented, File.ReadAllBytes(PathIn(studio, "Accents.txt")), "Reopening writes nothing.");
	});

	[DataTestMethod]
	[DataRow(MessageBoxOutcome.Yes, true, true)]
	[DataRow(MessageBoxOutcome.No, true, false)]
	[DataRow(MessageBoxOutcome.Cancel, false, false)]
	public void ReopenWithUnsavedChanges_AsksWhatToDoWithThem(MessageBoxOutcome answer, bool reopens, bool savesTheChanges) => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(answer);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		await File.WriteAllBytesAsync(PathIn(studio, "Accents.txt"), s_accented);

		EditorTab tab = await OpenAsync(studio, PathIn(studio, "Accents.txt"));
		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();

		InsertAtStart(tab, "x");

		bool done = await encodings.ReopenAsync(tab.DocumentUri, TextEncoding.FromCodePage(1251));

		Assert.AreEqual(reopens, done);
		Assert.AreEqual(1, messages.Questions.Count);
		Assert.AreEqual(savesTheChanges, File.ReadAllBytes(PathIn(studio, "Accents.txt")).Length == s_accented.Length + 1);

		Assert.IsTrue(encodings.TryGetFormat(tab.DocumentUri, out TextFileFormat format));
		Assert.AreEqual(reopens ? TextEncoding.FromCodePage(1251) : TextEncoding.Windows1252, format.Encoding);
	});

	[TestMethod]
	public void TheStatusBarListsNineFormats_UnicodeTheCommunityCodePagesAndTheTwoEastAsianPages()
	{
		TextFileFormat[] listed = [.. DocumentFormats.Listed];

		CollectionAssert.AreEqual(
			new[]
			{
				TextEncoding.Utf8, TextEncoding.Utf8, TextEncoding.Utf16LittleEndian, TextEncoding.Utf16BigEndian, TextEncoding.Windows1252,
				TextEncoding.FromCodePage(1250), TextEncoding.FromCodePage(1251), TextEncoding.FromCodePage(932), TextEncoding.FromCodePage(936)
			},
			listed.Select(static format => format.Encoding).ToArray());
		CollectionAssert.AreEqual(new[] { false, true, true, true, false, false, false, false, false }, listed.Select(static format => format.HasBom).ToArray(), "UTF-8 with and without a mark, UTF-16 with its mark.");

		foreach (int codePage in new[] { 1253, 1254, 1257 })
			CollectionAssert.DoesNotContain(listed.Select(static format => format.Encoding).ToArray(), TextEncoding.FromCodePage(codePage), "The Greek, Turkish and Baltic pages are not listed.");
	}

	[TestMethod]
	public void AWindows1250File_WithTheBytes0x8DAnd0x9D_OpensInItsCodePage_AndIsSavedBackByteIdentical() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		// 0x8D and 0x9D are letters in Windows-1250 (T with a caron) and undefined in Windows-1252, so only the last candidate reads the file; 0xB3 is the Polish l with a stroke.
		byte[] polish = [0x70, 0x6F, 0x8D, 0x9D, 0xB3, 0x0D, 0x0A];
		string path = PathIn(studio, "Polish.txt");

		await File.WriteAllBytesAsync(path, polish);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab? tab = await documents.OpenAsync(path);

		Assert.IsNotNull(tab, "The file opens although Windows-1252 refuses it.");

		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();

		Assert.IsTrue(encodings.TryGetFormat(tab.DocumentUri, out TextFileFormat format));
		Assert.AreEqual(TextEncoding.FromCodePage(1250), format.Encoding);

		var view = DocumentSession.GetView(tab);

		Assert.IsNotNull(view);
		Assert.AreEqual("po\u0164\u0165\u0142\r\n", view.Editor.Text);

		// A plain Save keeps the encoding of the file, with the edit and without it.
		Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded);
		CollectionAssert.AreEqual(polish, File.ReadAllBytes(path));

		InsertAtStart(tab, "x");

		Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded);
		CollectionAssert.AreEqual(Prefixed([0x78], polish), File.ReadAllBytes(path));

		view.Editor.Document.Remove(0, 1);

		Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded);
		CollectionAssert.AreEqual(polish, File.ReadAllBytes(path), "Saved back byte-identical.");
	});

	[TestMethod]
	public void AWindows1250File_ReopenedInItsCodePage_IsSavedBackByteIdentical_AndSaveWithEncodingOffersThePage() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		// 0xB3 is the Polish l with a stroke in Windows-1250 and the superscript three in Windows-1252, which opens the file first.
		byte[] polish = [0x70, 0x6F, 0xB3, 0x0D, 0x0A];
		string path = PathIn(studio, "Polish.txt");

		await File.WriteAllBytesAsync(path, polish);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = await OpenAsync(studio, path);
		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();

		Assert.IsTrue(encodings.TryGetFormat(tab.DocumentUri, out TextFileFormat opened));
		Assert.AreEqual(TextEncoding.Windows1252, opened.Encoding, "Windows-1252 takes the file first.");

		Assert.IsTrue(await encodings.ReopenAsync(tab.DocumentUri, TextEncoding.FromCodePage(1250)));

		var view = DocumentSession.GetView(tab);

		Assert.IsNotNull(view);
		Assert.AreEqual("po\u0142\r\n", view.Editor.Text);

		InsertAtStart(tab, "x");

		Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded);
		CollectionAssert.AreEqual(Prefixed([0x78], polish), File.ReadAllBytes(path), "The edit is saved in Windows-1250.");

		// Save with Encoding offers the page that Reopen offers, and does not refuse it.
		TextFileFormat page = DocumentFormats.Listed.Single(static format => format.Encoding == TextEncoding.FromCodePage(1250));

		Assert.IsTrue(await encodings.SaveWithEncodingAsync(tab.DocumentUri, page));
		CollectionAssert.AreEqual(Prefixed([0x78], polish), File.ReadAllBytes(path));
	});

	[TestMethod]
	public void SaveWithEncoding_ConvertsTheFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		await File.WriteAllBytesAsync(PathIn(studio, "Accents.txt"), s_accented);

		EditorTab tab = await OpenAsync(studio, PathIn(studio, "Accents.txt"));
		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();

		Assert.IsTrue(await encodings.SaveWithEncodingAsync(tab.DocumentUri, DocumentFormats.Listed[0]));

		// UTF-8 without a mark: the e with an acute accent is C3 A9, the u umlaut C3 BC, the euro sign E2 82 AC.
		CollectionAssert.AreEqual(new byte[] { 0x63, 0x61, 0x66, 0xC3, 0xA9, 0x20, 0xC3, 0xBC, 0x20, 0xE2, 0x82, 0xAC, 0x0D, 0x0A, 0x6F, 0x6B, 0x0D, 0x0A }, File.ReadAllBytes(PathIn(studio, "Accents.txt")));

		Assert.IsTrue(await encodings.SaveWithEncodingAsync(tab.DocumentUri, DocumentFormats.Utf8WithBom));

		byte[] bytes = File.ReadAllBytes(PathIn(studio, "Accents.txt"));

		CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF, 0x63 }, bytes[..4]);
		Assert.IsTrue(encodings.TryGetFormat(tab.DocumentUri, out TextFileFormat format));
		Assert.IsTrue(format.HasBom);
		Assert.AreEqual("UTF-8 with BOM", format.EncodingDisplayName);
	});

	[TestMethod]
	public void SaveWithAnEncodingThatCannotStoreTheText_IsRefusedAndChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		byte[] original = [0xE6, 0x97, 0xA5, 0x0D, 0x0A];

		await File.WriteAllBytesAsync(PathIn(studio, "Japanese.txt"), original);

		EditorTab tab = await OpenAsync(studio, PathIn(studio, "Japanese.txt"));
		var encodings = studio.Services.GetRequiredService<DocumentEncodingService>();

		Assert.IsFalse(await encodings.SaveWithEncodingAsync(tab.DocumentUri, DocumentFormats.Listed[4]));

		CollectionAssert.AreEqual(original, File.ReadAllBytes(PathIn(studio, "Japanese.txt")));
		Assert.IsTrue(encodings.TryGetFormat(tab.DocumentUri, out TextFileFormat format));
		Assert.AreEqual(TextEncoding.Utf8, format.Encoding, "The document keeps the format it had.");
		StringAssert.Contains(messages.Questions.Single().Message, "Windows-1252");
	});

	[TestMethod]
	public void ACharacterAWindows1252FileCannotStore_IsAskedAboutFirst_CancelKeepsTheFile() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(0);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		await File.WriteAllBytesAsync(PathIn(studio, "Accents.txt"), s_accented);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		EditorTab tab = await OpenAsync(studio, PathIn(studio, "Accents.txt"));

		InsertAtStart(tab, "\u65E5");

		DocumentSessionSaveResult refused = await documents.SaveAsync(tab.DocumentUri);

		Assert.AreEqual(DocumentSessionSaveOutcome.Unencodable, refused.Outcome);
		Assert.AreEqual(1, refused.Character!.Line);
		Assert.AreEqual(1, refused.Character.Column);
		Assert.AreEqual("\u65E5", refused.Character.Text);

		// The user's save asks first, naming the game requirement; Cancel is the default and keeps the file as it is.
		Assert.IsFalse(await confirmation.SaveUntilDoneAsync(documents, tab.DocumentUri, CancellationToken.None));

		StringAssert.Contains(messages.Questions.Single().Message, "Windows-1252");
		StringAssert.Contains(messages.Questions.Single().Message, "game");
		CollectionAssert.AreEqual(new[] { "Cancel", "Save as UTF-8 with BOM" }, messages.Questions.Single().CustomButtons!.ToArray());
		CollectionAssert.AreEqual(s_accented, File.ReadAllBytes(PathIn(studio, "Accents.txt")));
		Assert.IsTrue(documents.IsModified(tab.DocumentUri), "The text is still there.");
	});

	[TestMethod]
	public void FindUnencodable_NamesTheControlCharactersThatAWindowsPageLeavesUndefined_AndAPairOfSurrogatesAsOneCharacter()
	{
		UnencodableCharacter? control = DocumentFormats.FindUnencodable("ab\n\u0081", TextEncoding.Windows1252);

		Assert.IsNotNull(control, "U+0081 has no byte in Windows-1252, though a strict runtime encoder takes it.");
		Assert.AreEqual(2, control.Line);
		Assert.AreEqual(1, control.Column);

		UnencodableCharacter? pair = DocumentFormats.FindUnencodable("x\uD83D\uDE00", TextEncoding.Windows1252);

		Assert.IsNotNull(pair);
		Assert.AreEqual(2, pair.Column);
		Assert.AreEqual("\uD83D\uDE00", pair.Text);
		Assert.IsNull(DocumentFormats.FindUnencodable("caf\u00E9", TextEncoding.Windows1252));
	}

	[TestMethod]
	public void ACharacterAWindows1252FileCannotStore_CanBeKeptBySavingAsUtf8WithBom() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(1);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		await File.WriteAllBytesAsync(PathIn(studio, "Accents.txt"), s_accented);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		EditorTab tab = await OpenAsync(studio, PathIn(studio, "Accents.txt"));

		InsertAtStart(tab, "\u65E5");

		Assert.IsTrue(await confirmation.SaveUntilDoneAsync(documents, tab.DocumentUri, CancellationToken.None));

		byte[] bytes = File.ReadAllBytes(PathIn(studio, "Accents.txt"));

		CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF, 0xE6, 0x97, 0xA5 }, bytes[..6], "A byte-order mark and the character as UTF-8.");
		Assert.IsFalse(documents.IsModified(tab.DocumentUri));
	});

	[TestMethod]
	public void TheMenuOfTheItemOffersReopenAndSaveWithEveryEncoding_AndAClickRuns() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		await File.WriteAllBytesAsync(PathIn(studio, "Accents.txt"), s_accented);

		EditorTab tab = await OpenAsync(studio, PathIn(studio, "Accents.txt"));
		var item = studio.Services.GetServices<IStatusBarContributor>().OfType<EncodingStatusContributor>().Single();
		ContextMenu menu = item.CreateMenu()!;

		Assert.AreEqual(2, menu.Items.Count);

		var reopen = (MenuItem)menu.Items[0];
		var save = (MenuItem)menu.Items[1];

		Assert.AreEqual("Reopen with Encoding", reopen.Header);
		Assert.AreEqual("Save with Encoding", save.Header);
		Assert.IsTrue(reopen.Items.Cast<MenuItem>().Single(static entry => entry.IsChecked).Header.Equals("Windows-1252"), "The encoding of the file is checked.");
		Assert.IsTrue(save.Items.Cast<MenuItem>().Any(static entry => entry.Header.Equals("UTF-8 with BOM")));

		// A click on "UTF-8" in the save list converts the file.
		var utf8 = save.Items.Cast<MenuItem>().First(static entry => entry.Header.Equals("UTF-8"));

		utf8.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

		await WpfTestHost.WaitUntilAsync(() => File.ReadAllBytes(PathIn(studio, "Accents.txt")).Length > s_accented.Length, "the file is saved as UTF-8");
		Assert.AreEqual("UTF-8", item.Button.Content);
		_ = tab;
	});
}
