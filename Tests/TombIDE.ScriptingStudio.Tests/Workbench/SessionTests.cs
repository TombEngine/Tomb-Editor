using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.State;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Session;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The session of a project: the open tabs with their caret and scroll, the pinned and active tabs, the arrangement of
/// the dock and the layout in force, restored when the studio opens the project again.
/// </summary>
[TestClass]
public class SessionTests
{
	private static string LongText => string.Concat(Enumerable.Range(1, 200).Select(static line => $"line {line}\r\n"));

	[TestMethod]
	public void AnEmptySession_OpensTheMainScriptFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.AreEqual(1, documents.Views.Count);
		Assert.AreEqual("Script.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));
	});

	[TestMethod]
	public void ANonEmptySession_OpensOnlyTheSavedTabs() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();
		var firstDocuments = first.Services.GetRequiredService<DocumentSession>();

		// The main script opened at the first start; the user closes it and keeps the notes.
		_ = await firstDocuments.OpenAsync(Path.Combine(first.Root, "Notes.txt"));
		_ = await firstDocuments.Closer.CloseAsync(firstDocuments.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(Path.Combine(first.ScriptFolder, "Script.txt")))!);

		string root = await first.StopAsync();

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		var documents = second.Services.GetRequiredService<DocumentSession>();

		CollectionAssert.AreEqual(new[] { "Notes.txt" }, documents.Layout.Groups.SelectMany(static group => group.Tabs).Select(DocumentSession.GetTitle).ToArray());
	});

	[TestMethod]
	public void WhenEveryTabWasClosed_TheNextOpenShowsTheMainScriptAgain() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();
		var firstDocuments = first.Services.GetRequiredService<DocumentSession>();

		_ = await firstDocuments.Closer.CloseAllAsync();

		string root = await first.StopAsync();

		// The saved list is empty, so it holds nothing to restore, and WinForms opens the main script then too.
		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		Assert.AreEqual("Script.txt", DocumentSession.GetTitle(second.Services.GetRequiredService<DocumentSession>().Layout.ActiveTab!));
	});

	[TestMethod]
	public void CaretAndScrollAreRestoredForEachTab() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync(
			seed: studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), LongText);
				File.WriteAllText(Path.Combine(studio.Root, "Notes.txt"), LongText);
			});

		var documents = first.Services.GetRequiredService<DocumentSession>();
		EditorTab script = documents.Layout.ActiveTab!;
		EditorTab notes = (await documents.OpenAsync(Path.Combine(first.Root, "Notes.txt")))!;

		DocumentSession.GetView(script)!.Editor.CaretOffset = DocumentSession.GetView(script)!.Editor.Document.GetLineByNumber(40).Offset + 3;
		DocumentSession.GetView(notes)!.Editor.CaretOffset = DocumentSession.GetView(notes)!.Editor.Document.GetLineByNumber(120).Offset + 5;

		// The notes are the shown tab: scroll them so that line 100 is the first visible line.
		first.View.UpdateLayout();
		WpfTestHost.Flush();

		var notesView = DocumentSession.GetView(notes)!;

		notesView.Editor.ScrollToVerticalOffset(notesView.Editor.TextArea.TextView.GetVisualTopByDocumentLine(100));
		WpfTestHost.Flush();

		string root = await first.StopAsync();

		string saved = File.ReadAllText(Path.Combine(root, ".tide", "state", "tabs.json"));

		Assert.IsTrue(saved.Contains("\"firstVisibleLine\": 100", StringComparison.Ordinal), saved);

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		var restored = second.Services.GetRequiredService<DocumentSession>();
		Dictionary<string, EditorTab> tabs = restored.Layout.Groups.SelectMany(static group => group.Tabs).ToDictionary(DocumentSession.GetTitle);
		ScriptEditorView scriptView = DocumentSession.GetView(tabs["Script.txt"])!;
		ScriptEditorView restoredNotes = DocumentSession.GetView(tabs["Notes.txt"])!;

		Assert.AreEqual(new ICSharpCode.AvalonEdit.Document.TextLocation(40, 4), scriptView.Editor.TextArea.Caret.Location);
		Assert.AreEqual(new ICSharpCode.AvalonEdit.Document.TextLocation(120, 6), restoredNotes.Editor.TextArea.Caret.Location);
		Assert.AreSame(tabs["Notes.txt"], restored.Layout.ActiveTab, "The tab that was active is active again.");

		// The shown tab has a layout, so its first visible line is back once the dispatcher ran.
		await WpfTestHost.WaitUntilAsync(
			() =>
			{
				var textView = restoredNotes.Editor.TextArea.TextView;

				return restoredNotes.IsLoaded && textView.GetDocumentLineByVisualTop(textView.VerticalOffset + (textView.DefaultLineHeight / 2.0)) is { LineNumber: 100 };
			},
			$"the scroll position of the shown tab is restored (loaded {restoredNotes.IsLoaded}, offset {restoredNotes.Editor.TextArea.TextView.VerticalOffset}, viewport {restoredNotes.Editor.ViewportHeight}, extent {restoredNotes.Editor.ExtentHeight}, line {restoredNotes.Editor.TextArea.TextView.GetDocumentLineByVisualTop(restoredNotes.Editor.TextArea.TextView.VerticalOffset)?.LineNumber})");
	});

	[TestMethod]
	public void PinnedTabsSurviveARestart() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();
		var documents = first.Services.GetRequiredService<DocumentSession>();
		EditorTab notes = (await documents.OpenAsync(Path.Combine(first.Root, "Notes.txt")))!;

		documents.Layout.Pin(notes);

		string root = await first.StopAsync();

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		var restored = second.Services.GetRequiredService<DocumentSession>();

		Assert.IsTrue(restored.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Notes.txt").IsPinned);
		Assert.IsFalse(restored.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Script.txt").IsPinned);
	});

	[TestMethod]
	public void TheLayoutInForceIsRememberedPerProject() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();

		Assert.IsTrue(first.Services.GetRequiredService<StudioLayoutService>().Switch("Classic"));

		string root = await first.StopAsync();

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		Assert.AreEqual("Classic", second.Services.GetRequiredService<StudioLayoutService>().ActiveName);
	});

	[TestMethod]
	public void AProjectWithNoLayoutOfItsOwn_StartsInTheLayoutThatTheLayoutsFileNames() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();

		Assert.IsTrue(first.Services.GetRequiredService<StudioLayoutService>().Switch("Classic"));

		string root = await first.StopAsync();

		File.Delete(Path.Combine(root, ".tide", "state", "layout.json"));

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		Assert.AreEqual("Classic", second.Services.GetRequiredService<StudioLayoutService>().ActiveName);
	});

	[TestMethod]
	public void TheArrangementOfAProjectWhoseLayoutIsGone_IsNotKeptInAnotherLayoutOfTheUser() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();
		var layouts = first.Services.GetRequiredService<StudioLayoutService>();
		(EditorLayoutState editors, string panels) = layouts.Capture()!.Value;

		Assert.IsTrue(layouts.Layouts.Save("Other", editors, panels));
		Assert.IsTrue(layouts.Switch("Other"));

		string root = await first.StopAsync();
		string layoutFile = Path.Combine(root, ".tide", "state", "layout.json");

		File.WriteAllText(layoutFile, File.ReadAllText(layoutFile).Replace("\"Other\"", "\"Not there\"", StringComparison.Ordinal));

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		Assert.AreEqual("Default", second.Services.GetRequiredService<StudioLayoutService>().ActiveName);
	});

	[TestMethod]
	public void ADamagedLayoutFile_FallsBackToTheDefaultLayoutAndIsReplaced() => WpfTestHost.RunAsync(async () =>
	{
		string stateFolder = string.Empty;

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: harness =>
			{
				File.WriteAllText(Path.Combine(harness.ScriptFolder, "Script.txt"), "x");

				stateFolder = Path.Combine(harness.Root, ".tide", "state");
				Directory.CreateDirectory(stateFolder);
				File.WriteAllText(Path.Combine(stateFolder, "layout.json"), "{ this is not json");
				File.WriteAllText(Path.Combine(stateFolder, "tabs.json"), "{\"version\": 99, \"tabs\": []}");
			});

		Assert.AreEqual("Default", studio.Services.GetRequiredService<StudioLayoutService>().ActiveName);
		Assert.AreEqual(1, studio.Services.GetRequiredService<DocumentSession>().Views.Count, "No tab was restored, so the main script opens.");

		string root = await studio.StopAsync();

		// The next write replaced both files with the current form.
		StringAssert.Contains(File.ReadAllText(Path.Combine(root, ".tide", "state", "layout.json")), "\"version\": 1");
		StringAssert.Contains(File.ReadAllText(Path.Combine(root, ".tide", "state", "tabs.json")), "Script/Script.txt");

		Directory.Delete(root, recursive: true);
	});

	[TestMethod]
	public void AnUnreadableFile_IsNeverOverwritten() => WpfTestHost.RunAsync(async () =>
	{
		string layoutPath = string.Empty;
		FileStream? lockedFile = null;

		try
		{
			await using StudioHarness studio = await StudioHarness.StartAsync(
				seed: harness =>
				{
					File.WriteAllText(Path.Combine(harness.ScriptFolder, "Script.txt"), "x");

					string stateFolder = Path.Combine(harness.Root, ".tide", "state");

					Directory.CreateDirectory(stateFolder);

					layoutPath = Path.Combine(stateFolder, "layout.json");
					File.WriteAllText(layoutPath, "{ \"version\": 1, \"activeLayout\": \"Classic\" }");

					// Another program holds the file open, so it cannot be read: it may be intact.
					lockedFile = new FileStream(layoutPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
				});

			Assert.AreEqual("Default", studio.Services.GetRequiredService<StudioLayoutService>().ActiveName, "An unreadable file gives the default layout.");

			foreach (var step in studio.Services.GetServices<TombIDE.ScriptingStudio.Hosting.IStudioStopStep>())
				await step.StopAsync(CancellationToken.None);

			// The lock goes before the harness removes the folder.
			lockedFile?.Dispose();
			lockedFile = null;

			Assert.AreEqual("{ \"version\": 1, \"activeLayout\": \"Classic\" }", File.ReadAllText(layoutPath), "The unreadable file was not written over.");
		}
		finally
		{
			lockedFile?.Dispose();
		}
	});

	[TestMethod]
	public void AMissingMainScriptFile_OpensNothingAndLogsAWarning() => WpfTestHost.RunAsync(async () =>
	{
		var logs = new CapturingProvider();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: harness => File.WriteAllText(Path.Combine(harness.Root, "Notes.txt"), "x"),
			configure: services => services.AddLogging(builder => builder.AddProvider(logs)));

		Assert.AreEqual(0, studio.Services.GetRequiredService<DocumentSession>().Views.Count);
		Assert.IsTrue(logs.Warnings.Any(static message => message.Contains("main script file", StringComparison.OrdinalIgnoreCase)), "A warning names the missing main script.");
	});

	[TestMethod]
	public void ATabsFileThatNamesPathsOutsideTheProject_OpensNoneOfThem() => WpfTestHost.RunAsync(async () =>
	{
		string outside = Path.Combine(Path.GetTempPath(), "studio-outside-" + Guid.NewGuid().ToString("N") + ".txt");

		File.WriteAllText(outside, "secret");

		try
		{
			await using StudioHarness studio = await StudioHarness.StartAsync(
				seed: harness =>
				{
					File.WriteAllText(Path.Combine(harness.ScriptFolder, "Script.txt"), "x");

					string stateFolder = Path.Combine(harness.Root, ".tide", "state");

					Directory.CreateDirectory(stateFolder);

					string keys = string.Join(",", new[] { @"..\\..\\x", outside.Replace("\\", "\\\\"), @"\\\\server\\share\\file.txt", @".tide/state/layout.json" }.Select(static key => $"{{ \"key\": \"{key}\", \"caretLine\": 1, \"caretColumn\": 1, \"firstVisibleLine\": 1, \"pinned\": false }}"));

					File.WriteAllText(Path.Combine(stateFolder, "tabs.json"), $"{{ \"version\": 1, \"tabs\": [{keys}], \"active\": null }}");
				});

			var documents = studio.Services.GetRequiredService<DocumentSession>();

			// Nothing outside the project opened, so the main script did.
			CollectionAssert.AreEqual(new[] { "Script.txt" }, documents.Layout.Groups.SelectMany(static group => group.Tabs).Select(DocumentSession.GetTitle).ToArray());
		}
		finally
		{
			File.Delete(outside);
		}
	});

	[TestMethod]
	public void ADisposalThatRunsNoStopStep_StillWritesTheSavesThatWereUnderWay_TheLayoutAndTheLastOneIncluded() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness studio = await StudioHarness.StartAsync();

		var state = studio.Services.GetRequiredService<ProjectStateService>();
		var session = studio.Services.GetRequiredService<SessionPersistence>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string tabsFile = Path.Combine(studio.Root, ".tide", "state", "tabs.json");
		string layoutFile = Path.Combine(studio.Root, ".tide", "state", "layout.json");

		// The restore asked for a first save; let it end.
		await WpfTestHost.WaitUntilAsync(() => File.Exists(layoutFile), "the first save of the restore ended");
		await state.FlushAsync();

		// The write of tabs.json is held on the pool; the saves of the session wait behind it, so nothing of them is written when the studio is disposed.
		Held.Release.Reset();

		_ = state.WriteAsync("tabs.json", new Held { Name = "holding" });

		Assert.IsTrue(Held.Started.Wait(TimeSpan.FromSeconds(10)), "The held write started.");

		session.SaveNow();

		// A second save follows the first one, with a tab more: its writes come after the first save has ended.
		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		session.SaveNow();

		Task<string> disposal = studio.CrashAsync();

		Held.Release.Set();

		// The UI thread is busy while the files are written and the state service closes: the saves of the session go on only after that, so the disposal must wait for them.
		Thread.Sleep(600);

		string root = await disposal;

		try
		{
			StringAssert.Contains(File.ReadAllText(tabsFile), "Notes.txt", "The second save, which was asked for before the disposal, is on disk.");
			Assert.IsTrue(File.Exists(layoutFile));
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	});

	private sealed class Held
	{
		public static ManualResetEventSlim Release { get; } = new(false);

		public static ManualResetEventSlim Started { get; } = new(false);

		[JsonConverter(typeof(HeldConverter))]
		public string Name { get; set; } = string.Empty;
	}

	// Holds the thread that serializes the document until the test lets go.
	private sealed class HeldConverter : JsonConverter<string>
	{
		public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
			=> reader.GetString() ?? string.Empty;

		public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
		{
			Held.Started.Set();
			_ = Held.Release.Wait(TimeSpan.FromSeconds(20));
			writer.WriteStringValue(value);
		}
	}

	private sealed class CapturingProvider : ILoggerProvider
	{
		public List<string> Warnings { get; } = [];

		public ILogger CreateLogger(string categoryName)
			=> new Capture(this);

		public void Dispose()
		{ }

		private sealed class Capture(CapturingProvider owner) : ILogger
		{
			public IDisposable? BeginScope<TState>(TState state)
				where TState : notnull
				=> null;

			public bool IsEnabled(LogLevel logLevel)
				=> true;

			public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
			{
				if (logLevel == LogLevel.Warning)
					owner.Warnings.Add(formatter(state, exception));
			}
		}
	}
}
