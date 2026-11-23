using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Text;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Integration;

namespace TombIDE.ScriptingStudio.Tests.Automation;

/// <summary>
/// The level requests of ProjectMaster on every engine, with the files they change closed, open without unsaved text, and open with unsaved text of the user (plan phase 9, parity
/// inventory 10, the finishing rules of the silent actions): a file that was not open is saved and released, a file that was open and clean is saved, a file with unsaved text of
/// the user keeps the change unsaved, the active tab stays active, every save is an automation save (it never builds on save, T36), the sidebar is told once, and one undo
/// step takes the whole request back.
/// </summary>
[TestClass]
public class FinishingRulesTests
{
	private const string IrisScript = "[Options]\r\nPlugin= 0, Video, IGNORE\r\n\r\n[Level]\r\nName= Caves\r\nLevel= DATA\\CAVES, 110\r\n";
	private const string IrisLanguage = "[Strings]\r\nCaves\r\nEMPTY STRING SLOT 5\r\n[ExtraNG]\r\n0: First\r\n";
	private const string GameFlow = "OPTIONS:\r\n\tGAME: TR3\r\nEND:\r\n";
	private const string TenScript = "-- Flow\r\n\r\nTEN.Flow.AddLevel(Jungle)\r\n";
	private const string TenLanguage = "local strings =\r\n{\r\n\tJungle = { \"Jungle\" },\r\n}\r\n\r\nTEN.Flow.SetStrings(strings)\r\n";
	private const string TrxFlow = "{\n    \"engine\": 2,\n    \"levels\": [\n        {\n            \"path\": \"level1.tr2\",\n            \"music_track\": 3,\n        },\n    ],\n}\n";
	private const string TrxStrings = "{\n    \"levels\": [\n        {\n            \"title\": \"First Level\",\n        },\n    ],\n}\n";

	private static readonly LevelRegistration s_level = new("Temple", "temple", 29, Horizon: true);
	private static readonly LevelRegistration s_longLevel = new("My Level", "MyLevel", 5, Horizon: true);

	static FinishingRulesTests()
		=> Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

	public static IEnumerable<object[]> Requests()
	{
		// Name, game, main script, files of the project (relative to the script folder), the request, and what each file must contain afterwards.
		yield return Case("TR4 register", TRVersion.Game.TR4, "Script.txt", Iris(), static r => r.RegisterLevelAsync(s_level), ("Script.txt", "Name= Temple"), ("English.txt", "Temple"));
		yield return Case("TRNG register", TRVersion.Game.TRNG, "Script.txt", Iris(), static r => r.RegisterLevelAsync(s_level), ("Script.txt", "Level= DATA\\TEMPLE, 29"), ("English.txt", "Temple"));
		yield return Case("TRNG rename", TRVersion.Game.TRNG, "Script.txt", Iris(), static r => r.RenameLevelAsync("Caves", "Dungeon"), ("Script.txt", "Name= Dungeon"), ("English.txt", "Dungeon"));
		yield return Case("TRNG plugin entry", TRVersion.Game.TRNG, "Script.txt", Iris(), static r => r.AddPluginEntryAsync("Sound"), ("Script.txt", "Plugin= 1, Sound, IGNORE"));
		yield return Case("TRNG NG string", TRVersion.Game.TRNG, "Script.txt", Iris(), static r => r.AddNgStringAsync("Second"), ("English.txt", "1: Second"));
		yield return Case("TR2 register", TRVersion.Game.TR2, "Script.txt", new() { ["Script.txt"] = GameFlow.Replace("TR3", "TR2", StringComparison.Ordinal) }, static r => r.RegisterLevelAsync(s_longLevel), ("Script.txt", "LEVEL: My Level"));
		yield return Case("TR3 register", TRVersion.Game.TR3, "Script.txt", new() { ["Script.txt"] = GameFlow }, static r => r.RegisterLevelAsync(s_longLevel), ("Script.txt", "LEVEL: My Level"));
		yield return Case("TR3 rename", TRVersion.Game.TR3, "Script.txt", new() { ["Script.txt"] = GameFlow + "\r\nLEVEL: Jungle\r\nEND:\r\n" }, static r => r.RenameLevelAsync("Jungle", "Deep Jungle"), ("Script.txt", "LEVEL: Deep Jungle"));
		yield return Case("TR1X register", TRVersion.Game.TR1X, "gameflow.json5", new() { ["gameflow.json5"] = TrxFlow, ["strings.json5"] = TrxStrings }, static r => r.RegisterLevelAsync(s_level), ("gameflow.json5", "\"music_track\": 29"), ("strings.json5", "\"title\": \"Temple\""));
		yield return Case("TEN register", TRVersion.Game.TombEngine, "Gameflow.lua", new() { ["Gameflow.lua"] = TenScript, ["Strings.lua"] = TenLanguage }, static r => r.RegisterLevelAsync(s_longLevel), ("Gameflow.lua", "TEN.Flow.AddLevel(MyLevel)"), ("Strings.lua", "MyLevel = { \"My Level\" }"), (@"Levels\MyLevel.lua", "LevelFuncs.OnLoad = function() end"));
		yield return Case("TEN rename", TRVersion.Game.TombEngine, "Gameflow.lua", new() { ["Gameflow.lua"] = TenScript, ["Strings.lua"] = TenLanguage }, static r => r.RenameLevelAsync("Jungle", "Deep Jungle"), ("Strings.lua", "Jungle = { \"Deep Jungle\" }"));

		static Dictionary<string, string> Iris()
			=> new() { ["Script.txt"] = IrisScript, ["English.txt"] = IrisLanguage };

		static object[] Case(string name, TRVersion.Game game, string main, Dictionary<string, string> files, Func<IScriptingStudioRequests, Task> act, params (string File, string Contains)[] expect)
			=> [new RequestCase(name, game, main, files, act, expect)];
	}

	public sealed record RequestCase(string Name, TRVersion.Game Game, string Main, Dictionary<string, string> Files, Func<IScriptingStudioRequests, Task> Act, (string File, string Contains)[] Expect)
	{
		public override string ToString() => Name;
	}

	private static string TextOf(DocumentSession documents, string path)
		=> DocumentSession.ViewOf(documents.Layout.FindTab(DocumentUri.FromLocalPath(path)))?.Editor.Text ?? throw new AssertFailedException(path + " is not open.");

	private static Task<StudioHarness> StartAsync(RequestCase request)
		=> StudioHarness.StartAsync(
			seed: studio =>
			{
				foreach ((string file, string text) in request.Files)
					File.WriteAllText(Path.Combine(studio.ScriptFolder, file), text);

				File.WriteAllText(Path.Combine(studio.Root, "Notes.txt"), "notes\r\n");
			},
			gameVersion: request.Game,
			mainScriptName: request.Main,
			hasLanguageFile: request.Game is TRVersion.Game.TR4 or TRVersion.Game.TRNG);

	private sealed class Watch
	{
		public Watch(StudioHarness studio, DocumentSession documents)
		{
			documents.Saved += (_, e) => Origins.Add(e.Origin);
			studio.Services.GetRequiredService<ProjectScope>().ExternalContentChanged += (_, _) => Flashes++;
		}

		public List<DocumentSaveOrigin> Origins { get; } = [];

		public int Flashes { get; private set; }
	}

	// Closes whatever the session restored, opens the files the case wants open (in the background), and opens the notes as the tab of the user.
	private static async Task<EditorTab> PrepareAsync(StudioHarness studio, DocumentSession documents, RequestCase request, bool openTargets)
	{
		_ = await documents.Closer.CloseAllAsync();
		await documents.SettleViewsAsync();

		// A closed tab leaves its clean document in the store (the undo history stays); a file that was never opened has none, so the session starts from there.
		foreach (DocumentSnapshot kept in documents.Store.GetSnapshots().ToList())
			await documents.ReleaseAsync(kept.DocumentUri);

		if (openTargets)
		{
			foreach (string file in request.Files.Keys)
				_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, file), activate: false, editorId: TextStudioEditor.Id);
		}

		EditorTab notes = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;

		Assert.AreSame(notes, documents.Layout.ActiveTab);

		return notes;
	}

	[TestMethod]
	[DynamicData(nameof(Requests), DynamicDataSourceType.Method)]
	public void WithTheFilesClosed_TheyAreSavedAndReleased_AndTheActiveTabStays(RequestCase request) => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(request);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab notes = await PrepareAsync(studio, documents, request, openTargets: false);
		var watch = new Watch(studio, documents);

		// A background service of the studio can have the main script in the store at this moment (seen in a full run of the suite: it is clean and no tab shows it); the request must
		// not leave a file there that it found out of it.
		HashSet<string> inStoreBefore = new(documents.Store.GetSnapshots().Select(static snapshot => snapshot.DocumentUri.LocalPath ?? string.Empty), StringComparer.OrdinalIgnoreCase);

		await request.Act(studio.Services.GetRequiredService<ScriptRequestRouter>());

		foreach ((string file, string contains) in request.Expect)
		{
			string path = Path.Combine(studio.ScriptFolder, file);

			StringAssert.Contains(File.ReadAllText(path), contains, file + " on disk");

			if (!inStoreBefore.Contains(Path.GetFullPath(path)))
			{
				// The release follows the write on the dispatcher; under the load of a full run it can trail the call by a moment.
				DateTime until = DateTime.UtcNow.AddSeconds(8);

				while (documents.Store.TryGetSnapshot(DocumentUri.FromLocalPath(path), out _) && DateTime.UtcNow < until)
					await Task.Delay(50);

				Assert.IsFalse(documents.Store.TryGetSnapshot(DocumentUri.FromLocalPath(path), out _), file + " is released: a document that nobody shows is not kept. Store: " + string.Join(", ", documents.Store.GetSnapshots().Select(static snapshot => Path.GetFileName(snapshot.DocumentUri.LocalPath) + (snapshot.IsDirty ? "*" : string.Empty))) + "; tabs: " + string.Join(", ", documents.Views.Select(static view => Path.GetFileName(view.DocumentUri?.LocalPath))));
			}

			Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(path)), file + " opens no tab.");
		}

		Assert.AreSame(notes, documents.Layout.ActiveTab, "The active tab stays active.");
		Assert.IsTrue(watch.Origins.Count >= request.Expect.Length && watch.Origins.All(static origin => origin == DocumentSaveOrigin.Automation), "Every save is an automation save: " + string.Join(", ", watch.Origins));
		Assert.AreEqual(1, watch.Flashes, "The sidebar is told once.");
	});

	[TestMethod]
	[DynamicData(nameof(Requests), DynamicDataSourceType.Method)]
	public void WithTheFilesOpenAndClean_TheyAreEditedInTheirTabs_AndSaved_AsOneUndoStep(RequestCase request) => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(request);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab notes = await PrepareAsync(studio, documents, request, openTargets: true);
		var watch = new Watch(studio, documents);

		await request.Act(studio.Services.GetRequiredService<ScriptRequestRouter>());

		foreach ((string file, string contains) in request.Expect)
		{
			string path = Path.Combine(studio.ScriptFolder, file);

			if (request.Files.ContainsKey(file))
			{
				StringAssert.Contains(TextOf(documents, path), contains, file + " in its tab");
				Assert.IsFalse(documents.IsModified(DocumentUri.FromLocalPath(path)), file + " was clean and is saved, as WinForms did.");
			}

			StringAssert.Contains(File.ReadAllText(path), contains, file + " on disk");
		}

		Assert.AreSame(notes, documents.Layout.ActiveTab, "The active tab stays active.");
		Assert.IsTrue(watch.Origins.All(static origin => origin == DocumentSaveOrigin.Automation), "Every save is an automation save: " + string.Join(", ", watch.Origins));
		Assert.AreEqual(1, watch.Flashes);

		// One undo step puts the text of every open file back (the files keep what was registered until the user saves).
		string firstChanged = request.Expect.First(expect => request.Files.ContainsKey(expect.File)).File;

		_ = await documents.Undo.UndoAsync(documents.Undo.GetHistory(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, firstChanged))));

		foreach ((string file, string text) in request.Files)
		{
			if (request.Expect.Any(expect => expect.File == file))
				await WpfTestHost.WaitUntilAsync(() => TextOf(documents, Path.Combine(studio.ScriptFolder, file)) == text, file + " is back as it was");
		}
	});

	[TestMethod]
	[DynamicData(nameof(Requests), DynamicDataSourceType.Method)]
	public void WithAFileThatHasUnsavedTextOfTheUser_TheChangeStaysUnsaved_AndTheOtherFilesAreSaved(RequestCase request) => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(request);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab notes = await PrepareAsync(studio, documents, request, openTargets: true);

		// The user typed into the first file that the request changes.
		string typedFile = request.Expect.First(expect => request.Files.ContainsKey(expect.File)).File;
		string typedPath = Path.Combine(studio.ScriptFolder, typedFile);
		string typedOriginal = request.Files[typedFile];
		var typedView = DocumentSession.ViewOf(documents.Layout.FindTab(DocumentUri.FromLocalPath(typedPath)))!;

		typedView.Editor.Document.Insert(typedView.Editor.Document.TextLength, "\r\n-- typed by the user");

		Assert.IsTrue(documents.IsModified(DocumentUri.FromLocalPath(typedPath)));

		var watch = new Watch(studio, documents);

		await request.Act(studio.Services.GetRequiredService<ScriptRequestRouter>());

		foreach ((string file, string contains) in request.Expect)
		{
			string path = Path.Combine(studio.ScriptFolder, file);

			if (file == typedFile)
			{
				StringAssert.Contains(typedView.Editor.Text, contains, "The change is in the tab of the user.");
				StringAssert.Contains(typedView.Editor.Text, "typed by the user", "The typing of the user is kept.");
				Assert.IsTrue(documents.IsModified(DocumentUri.FromLocalPath(path)), "The user decides: the file stays unsaved.");
				Assert.AreEqual(typedOriginal, File.ReadAllText(path), "The file on disk is not written.");
			}
			else
			{
				StringAssert.Contains(File.ReadAllText(path), contains, file + " on disk");
			}
		}

		Assert.AreSame(notes, documents.Layout.ActiveTab, "The active tab stays active.");
		Assert.IsTrue(watch.Origins.All(static origin => origin == DocumentSaveOrigin.Automation), "Every save is an automation save: " + string.Join(", ", watch.Origins));
		Assert.AreEqual(1, watch.Flashes);
	});

	[TestMethod]
	public void AClosedWindows1252File_KeepsItsEncoding_WhenARequestChangesIt() => WpfTestHost.RunAsync(async () =>
	{
		// T47a: the language file of a game is Windows-1252; a silent edit must not turn the accent of the author into UTF-8 or add a byte order mark.
		byte[] language = Encoding.GetEncoding(1252).GetBytes("[Strings]\r\nCafé\r\nEMPTY STRING SLOT 5\r\n");

		await using StudioHarness studio = await StudioHarness.StartAsync(seed: studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), IrisScript);
			File.WriteAllBytes(Path.Combine(studio.ScriptFolder, "English.txt"), language);
		});

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.Closer.CloseAllAsync();

		await studio.Services.GetRequiredService<ScriptRequestRouter>().RegisterLevelAsync(new LevelRegistration("Café Noir", "cafe", 12, Horizon: false));

		byte[] after = File.ReadAllBytes(Path.Combine(studio.ScriptFolder, "English.txt"));
		string text = Encoding.GetEncoding(1252).GetString(after);

		Assert.IsFalse(after.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()), "No byte order mark.");
		StringAssert.Contains(text, "Café\r\n", "The accent that was there is still the single byte of the game.");
		StringAssert.Contains(text, "Café Noir", "The accent of the new string is the single byte of the game.");
		CollectionAssert.DoesNotContain(after, (byte)0xC3, "No UTF-8 lead byte.");
	});
}
