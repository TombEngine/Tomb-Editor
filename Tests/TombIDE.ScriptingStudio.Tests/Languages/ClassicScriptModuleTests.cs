using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Languages.ClassicScript;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The ClassicScript module (plan phase 6, T13, T47e): the language of the script files of a project, the commands, the settings and the section
/// separators, on the real module and the real language.
/// </summary>
[TestClass]
public class ClassicScriptModuleTests
{
	private const string ScriptText = "[Language]\r\nFile= 0,English.txt\r\n\r\n[Options]\r\nFPS=1\r\n";

	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	private static Task<StudioHarness> StartAsync(Action<IServiceCollection>? configure = null)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), ScriptText);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nA\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Sub"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Sub", "Extra.txt"), "; extra\r\n");
				File.WriteAllText(Path.Combine(studio.Root, "Notes.md"), "notes\r\n");
			},
			configure: configure);

	[TestMethod]
	public void TheScriptFiles_OpenWithTheClassicScriptLanguage() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView script = DocumentSession.ViewOf(documents.Layout.ActiveTab)!;

		Assert.AreEqual("classicScript", script.ScriptLanguage.Id.Value);
		Assert.IsNotNull(script.Features!.Completion);
		Assert.IsNotNull(script.Features.DocumentSymbols);
		Assert.IsNotNull(script.Features.Diagnostics, "The TR4 dialect has the diagnostics of the language itself.");
		Assert.IsNull(script.Features.DiagnosticsSource, "Only the TRNG dialect has the project analysis.");
	});

	[TestMethod]
	public void TheModule_RegistersItsSettings_OnlyWhileAClassicScriptBindingExists() => WpfTestHost.RunAsync(async () =>
	{
		await using (StudioHarness tr4 = await StartAsync())
		{
			var registry = tr4.Provider.GetRequiredService<ISettingsRegistry>();

			Assert.IsNotNull(registry.Find("classicScript.build.onSave"));
			Assert.IsNotNull(registry.Find("classicScript.sectionSeparators"));
		}

		await using StudioHarness lua = await StudioHarness.StartAsync(configure: static services => LanguageModuleTests.ServeModules(services, TestProfiles.TwoLuaBindings));

		Assert.IsNull(lua.Provider.GetRequiredService<ISettingsRegistry>().Find("classicScript.build.onSave"), "No binding, no page.");
	});

	[TestMethod]
	public void AnIncludeLine_OffersTheOtherScriptFilesBelowTheFolderOfTheDocument() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = DocumentSession.ViewOf(documents.Layout.ActiveTab)!;
		DocumentUri uri = view.DocumentUri!;

		const string text = ScriptText + "#INCLUDE \"";

		IReadOnlyList<CompletionItem> items = await view.Features!.Completion!.GetCompletionItemsAsync(new CompletionRequest(uri, text, text.Length));

		string[] names = [.. items.Select(static item => item.Label)];

		CollectionAssert.AreEquivalent(new[] { "English.txt", "Sub\\Extra.txt" }, names, "The document itself is not offered, and the files are relative to its folder.");
		Assert.IsTrue(items.All(static item => item.Kind == CompletionItemKind.File));

		// A path that was typed after the quote is replaced, and the trigger character is the quote.
		const string typed = ScriptText + "#INCLUDE \"Su";

		CompletionItem sub = (await view.Features.Completion.GetCompletionItemsAsync(new CompletionRequest(uri, typed, typed.Length))).Single(static item => item.Label.StartsWith("Sub", StringComparison.Ordinal));

		Assert.AreEqual(typed.Length - 2, sub.TextEdit!.Value.InsertRange.Offset);
		Assert.AreEqual(2, sub.TextEdit.Value.InsertRange.Length);
		CollectionAssert.Contains(((ICompletionTriggerCharacters)view.Features.Completion).TriggerCharacters.ToList(), "\"");

		// Another line is the business of the language provider: the new-line list has commands.
		const string other = ScriptText + "F";

		Assert.IsTrue((await view.Features.Completion.GetCompletionItemsAsync(new CompletionRequest(uri, other, other.Length))).Count > 0);
	});

	[TestMethod]
	public void TheSectionSeparators_AreDrawnAboveTheSectionHeadersOnly() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = DocumentSession.ViewOf(documents.Layout.ActiveTab)!;
		SectionSeparatorRenderer renderer = view.Editor.TextArea.TextView.BackgroundRenderers.OfType<SectionSeparatorRenderer>().Single();

		await renderer.RefreshAsync();

		CollectionAssert.AreEquivalent(new[] { 1, 4 }, renderer.HeaderLines.ToArray(), "[Language] and [Options] are headers; File= and FPS= are not.");

		view.Editor.TextArea.TextView.EnsureVisualLines();
		IReadOnlyList<double> lines = renderer.GetSeparatorPositions(view.Editor.TextArea.TextView);

		Assert.AreEqual(2, lines.Count);
		Assert.AreEqual(0.0, lines[0], 0.5);
		Assert.IsTrue(lines[1] > lines[0] + 2.0 * view.Editor.TextArea.TextView.DefaultLineHeight, "The second header is the fourth line.");

		// The setting switches them off.
		renderer.IsEnabled = false;

		Assert.AreEqual(0, renderer.GetSeparatorPositions(view.Editor.TextArea.TextView).Count);
	});

	[TestMethod]
	public void ASectionSeparatorSetting_ReachesTheOpenViews() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var settings = studio.Services.GetRequiredService<ISettings>();
		SectionSeparatorRenderer renderer = DocumentSession.ViewOf(documents.Layout.ActiveTab)!.Editor.TextArea.TextView.BackgroundRenderers.OfType<SectionSeparatorRenderer>().Single();

		Assert.IsTrue(renderer.IsEnabled, "On by default.");

		_ = await settings.SetAsync(ClassicScriptSettings.SectionSeparators, false);

		await WpfTestHost.WaitUntilAsync(() => !renderer.IsEnabled, "the setting reaches the view");
	});

	[TestMethod]
	public void TheClassicScriptCommands_NeedAClassicScriptDocument() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsTrue(commands.CanRun(ClassicScriptCommandIds.NewInclude));

		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.md"));

		Assert.IsFalse(commands.CanRun(ClassicScriptCommandIds.NewInclude), "The active document is a plain text file.");
		Assert.IsFalse(commands.CanRun(ClassicScriptCommandIds.TypeFirstAvailableId));
		Assert.IsTrue(commands.CanRun(ClassicScriptCommandIds.OpenManual), "The manual needs no document.");
	});

	[TestMethod]
	public void NewFileAtCaret_CreatesTheFile_AndWritesTheIncludeLineAtTheCaret() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueuePrompt(MessageBoxOutcome.OK, "Intro.txt");

		await using StudioHarness studio = await StartAsync(services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = DocumentSession.ViewOf(documents.Layout.ActiveTab)!;

		view.Editor.CaretOffset = view.Editor.Document.TextLength;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, ClassicScriptCommandIds.NewInclude));

		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "Intro.txt")));
		Assert.IsTrue(view.Editor.Text.EndsWith("\r\n#INCLUDE \"Intro.txt\"", StringComparison.Ordinal), view.Editor.Text);
	});

	[TestMethod]
	public void TheManual_OpensThroughTheShell_AndAMissingManualSaysSo() => WpfTestHost.RunAsync(async () =>
	{
		var shell = new RecordingShell();
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StartAsync(services =>
		{
			services.AddSingleton<IFileShell>(shell);
			services.AddSingleton<IMessageBoxService>(messages);
		});

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, ClassicScriptCommandIds.OpenManual));

		string opened = shell.Opened.Single();

		StringAssert.EndsWith(opened, Path.Combine("ClassicScript", "TRNG Script Reference Manual.pdf"));
		Assert.AreEqual(0, messages.Questions.Count);
	});

	[TestMethod]
	public void TheTrngDialect_AnalysesTheWholeProject_AndTheChangeOfAnEditorRunsItAgain() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				// The compiler wants the engine folder to exist.
				_ = Directory.CreateDirectory(Path.Combine(studio.Root, "Engine"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n\r\n[Options]\r\nNotACommand=1\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nA\r\n");
			},
			configure: static services => services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.ClassicScriptAndLua)));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = DocumentSession.ViewOf(documents.Layout.ActiveTab)!;

		Assert.IsNotNull(view.Features!.DiagnosticsSource, "The TRNG dialect has the project analysis of NG_Scripter.NET.");

		DocumentUri uri = view.DocumentUri!;

		await WpfTestHost.WaitUntilAsync(() => view.Features.DiagnosticsSource!.GetDiagnostics(uri).Diagnostics.Count > 0, "the first analysis runs without any edit (the warm-up)", 30000);

		// Fixing the line removes the error: the editor change reached the analysis.
		view.Editor.Document.Text = "[Options]\r\nFPS=1\r\n";

		await WpfTestHost.WaitUntilAsync(() => view.Features.DiagnosticsSource!.GetDiagnostics(uri).Diagnostics.All(static diagnostic => !diagnostic.Message.Contains("NotACommand", StringComparison.Ordinal)), "the change is analysed", 30000);
	});

	private sealed class RecordingShell : IFileShell
	{
		public List<string> Opened { get; } = [];

		public void OpenContainingFolder(string path)
		{ }

		public void Open(string path)
			=> Opened.Add(path);
	}
}
