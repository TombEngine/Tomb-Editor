using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Wpf.Indentation;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Editing;

/// <summary>
/// The editing commands of the quality-of-life slice (owner feedback 2): what each one does to the active editor, the keys it declares, and that it is unavailable, with
/// the reason, while no editor is open.
/// </summary>
[TestClass]
public class EditorFeatureCommandsTests
{
	private static async Task<ScriptEditorView> OpenAsync(StudioHarness studio, string name)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, name));

		return documents.ActiveView!;
	}

	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	private static void Seed(StudioHarness studio)
	{
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
		File.WriteAllText(Path.Combine(studio.Root, "Brackets.txt"), "(a [b] c)\r\n");
	}

	[TestMethod]
	public void GoToBracket_MovesTheCaretToThePartnerOfTheBracketItTouches() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Brackets.txt");

		view.Editor.CaretOffset = 0;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditGoToBracket));
		Assert.IsTrue(view.Editor.CaretOffset >= 8, $"The caret went to the closing bracket: {view.Editor.CaretOffset}");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditGoToBracket));
		Assert.IsTrue(view.Editor.CaretOffset <= 1, $"And back to the first one: {view.Editor.CaretOffset}");
	});

	[TestMethod]
	public void GoToBracket_HasTheKeyOfVisualStudioCode_AndIsUnavailableWithNoEditor() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		string text = keys.GetDisplayText(EditorCommandIds.EditGoToBracket);

		Assert.AreEqual("Ctrl+Shift+\\", text);

		_ = await studio.Services.GetRequiredService<DocumentSession>().Closer.CloseAllAsync();

		Assert.IsFalse(studio.Provider.GetRequiredService<CommandHost>().CanRun(EditorCommandIds.EditGoToBracket));
	});
	private static string TextOf(ScriptEditorView view)
		=> view.Editor.Text.Replace("\r\n", "\n");

	private static async Task<ScriptEditorView> OpenLinesAsync(StudioHarness studio, string text, int caretLine)
	{
		File.WriteAllText(Path.Combine(studio.Root, "Lines.txt"), text);

		ScriptEditorView view = await OpenAsync(studio, "Lines.txt");

		view.Editor.CaretOffset = view.Editor.Document.GetLineByNumber(caretLine).Offset;

		return view;
	}

	[TestMethod]
	public void TheLineCommands_ChangeTheLinesOfTheCaret_EachInOneUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenLinesAsync(studio, "one\ntwo\nthree\nfour\n", caretLine: 2);

		(string Id, string Expected)[] steps =
		[
			(EditorCommandIds.EditDuplicateLineDown, "one\ntwo\ntwo\nthree\nfour\n"),
			(EditorCommandIds.EditMoveLineUp, "two\none\ntwo\nthree\nfour\n"),
			(EditorCommandIds.EditDeleteLine, "one\ntwo\nthree\nfour\n"),
		];

		foreach ((string id, string expected) in steps)
		{
			string before = TextOf(view);

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, id), id);
			Assert.AreEqual(expected, TextOf(view), id);

			view.Editor.Undo();

			Assert.AreEqual(before, TextOf(view), $"{id} is one undo step.");

			view.Editor.Redo();
		}
	});

	[TestMethod]
	public void InsertLineBelow_AndAbove_StartALine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenLinesAsync(studio, "one\ntwo\n", caretLine: 1);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditInsertLineBelow));
		Assert.AreEqual("one\n\ntwo\n", TextOf(view));
		Assert.AreEqual(2, view.Editor.TextArea.Caret.Line);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditInsertLineAbove));
		Assert.AreEqual("one\n\n\ntwo\n", TextOf(view));
		Assert.AreEqual(2, view.Editor.TextArea.Caret.Line);
	});

	[TestMethod]
	public void DuplicateLineUp_AndMoveLineDown_ActOnTheCaretLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenLinesAsync(studio, "a\nb\nc\n", caretLine: 2);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditDuplicateLineUp));
		Assert.AreEqual("a\nb\nb\nc\n", TextOf(view));

		view.Editor.CaretOffset = view.Editor.Document.GetLineByNumber(1).Offset;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditMoveLineDown));
		Assert.AreEqual("b\na\nb\nc\n", TextOf(view));
	});

	[TestMethod]
	public void SortReverseAndRemoveDuplicates_WorkOnTheSelectedLines() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenLinesAsync(studio, "pear\napple\npear\nfig\n", caretLine: 1);

		view.Editor.SelectAll();

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditSortLinesAscending));
		Assert.AreEqual("apple\nfig\npear\npear\n", TextOf(view));

		view.Editor.SelectAll();

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditRemoveDuplicateLines));
		Assert.AreEqual("apple\nfig\npear\n", TextOf(view));

		view.Editor.SelectAll();

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditReverseLines));
		Assert.AreEqual("pear\nfig\napple\n", TextOf(view));

		view.Editor.SelectAll();

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditSortLinesDescending));
		Assert.AreEqual("pear\nfig\napple\n", TextOf(view));
	});

	[TestMethod]
	public void JoinLines_AndChangeCase_ChangeTheText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenLinesAsync(studio, "first\n  second\nthird\n", caretLine: 1);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditJoinLines));
		Assert.AreEqual("first second\nthird\n", TextOf(view));

		view.Editor.Select(0, 5);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditToggleCase));
		Assert.AreEqual("FIRST second\nthird\n", TextOf(view));
	});

	[TestMethod]
	public void TheLineCommands_HaveTheKeysOfVisualStudioCode_AndAreUnavailableWithNoEditor() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		// The whole text of each key: "Alt+Up" is also a part of "Shift+Alt+Up", so a part is no proof of a chord.
		void AssertKeys(string id, string expected)
			=> Assert.AreEqual(expected, keys.GetDisplayText(id), id);

		AssertKeys(EditorCommandIds.EditDuplicateLineDown, "Shift+Alt+Down");
		AssertKeys(EditorCommandIds.EditDuplicateLineUp, "Shift+Alt+Up");
		AssertKeys(EditorCommandIds.EditMoveLineUp, "Alt+Up");
		AssertKeys(EditorCommandIds.EditMoveLineDown, "Alt+Down");
		AssertKeys(EditorCommandIds.EditDeleteLine, "Ctrl+Shift+K");
		AssertKeys(EditorCommandIds.EditInsertLineBelow, "Ctrl+Enter");
		AssertKeys(EditorCommandIds.EditInsertLineAbove, "Ctrl+Shift+Enter");
		AssertKeys(EditorCommandIds.EditGoToBracket, "Ctrl+Shift+\\");
		AssertKeys(EditorCommandIds.ViewToggleWordWrap, "Alt+Z");

		// The commands that VS Code gives no key have none here, so the user binds one.
		foreach (string id in new[] { EditorCommandIds.EditJoinLines, EditorCommandIds.EditSortLinesAscending, EditorCommandIds.EditSortLinesDescending, EditorCommandIds.EditReverseLines, EditorCommandIds.EditRemoveDuplicateLines, EditorCommandIds.EditToggleCase, EditorCommandIds.ViewToggleRenderWhitespace, EditorCommandIds.ViewToggleIndentationGuides, EditorCommandIds.ViewToggleScrollMap, EditorCommandIds.ViewToggleMinimap })
			AssertKeys(id, string.Empty);

		_ = await studio.Services.GetRequiredService<DocumentSession>().Closer.CloseAllAsync();

		var host = studio.Provider.GetRequiredService<CommandHost>();

		foreach (string id in new[] { EditorCommandIds.EditDuplicateLineUp, EditorCommandIds.EditMoveLineDown, EditorCommandIds.EditDeleteLine, EditorCommandIds.EditJoinLines, EditorCommandIds.EditSortLinesAscending })
			Assert.IsFalse(host.CanRun(id), $"{id} needs an editor.");

		Assert.IsTrue(host.CanRun(EditorCommandIds.ViewToggleWordWrap), "A toggle of the view needs no editor: it is a setting.");
	});

	[TestMethod]
	public void TheToggles_FlipTheSettingsTheEditorsFollow_AndTheMenuItemsShowTheState() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Brackets.txt");
		var settings = studio.Services.GetRequiredService<ISettings>();
		MenuItem viewMenu = studio.View.Menu.Items.OfType<MenuItem>().Single(static item => MenuHeader.Of(item.Header) == "View");

		bool IsChecked(string header)
			=> MenuHeader.ShownDeep(viewMenu).Single(item => MenuHeader.Of(item.Header) == header).IsChecked;

		Assert.IsFalse(view.Editor.WordWrap);
		Assert.IsFalse(IsChecked("Word Wrap"));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleWordWrap));
		await WpfTestHost.WaitUntilAsync(() => view.Editor.WordWrap, "the editor to wrap");

		Assert.IsTrue(settings.Get(EditorSettings.WordWrap));
		Assert.IsTrue(IsChecked("Word Wrap"));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleRenderWhitespace));
		await WpfTestHost.WaitUntilAsync(() => view.Editor.Options.ShowSpaces && view.Editor.Options.ShowTabs, "the whitespace to show");

		Assert.IsTrue(IsChecked("Render Whitespace"));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleIndentationGuides));
		await WpfTestHost.WaitUntilAsync(() => !view.Editor.TextArea.TextView.BackgroundRenderers.OfType<IndentationGuideRenderer>().Any(), "the guides to go");

		Assert.IsFalse(IsChecked("Indentation Guides"));

		Assert.IsTrue(IsChecked("Minimap"), "The minimap is on by default.");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleMinimap));
		await WpfTestHost.WaitUntilAsync(() => !view.Overview.IsMinimapShown, "the minimap to go");

		Assert.IsFalse(IsChecked("Minimap"));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleMinimap));
		await WpfTestHost.WaitUntilAsync(() => view.Overview.IsMinimapShown, "the minimap to show");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleScrollMap));
		await WpfTestHost.WaitUntilAsync(() => view.Overview.Visibility == System.Windows.Visibility.Collapsed, "the scroll map to go");

		Assert.IsFalse(IsChecked("Scroll Map"));
		Assert.IsTrue(IsChecked("Minimap"), "The minimap setting stays on, though the strip it needs is off.");

		// A second run flips each one back.
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleWordWrap));
		await WpfTestHost.WaitUntilAsync(() => !view.Editor.WordWrap, "the editor to stop wrapping");
	});

	[TestMethod]
	public void AToggle_WritesTheScopeThatDefinesTheValue_TheProjectFileWhenTheProjectOverridesIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();

		Assert.IsTrue(settings.HasProjectScope);

		// The project sets word wrap off (and says nothing of the guides): a toggle of the wrap changes the project file, a toggle of the guides the settings of the user.
		_ = await settings.SetValueAsync(EditorSettings.WordWrap, false, SettingScopes.Project);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleWordWrap));
		Assert.AreEqual(true, settings.GetStoredValue(EditorSettings.WordWrap, SettingScopes.Project), "The project file holds the new value.");
		Assert.IsFalse(settings.IsSet(EditorSettings.WordWrap, SettingScopes.User), "The settings of the user are as they were.");
		Assert.IsTrue(settings.Get(EditorSettings.WordWrap));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleIndentationGuides));
		Assert.AreEqual(false, settings.GetStoredValue(EditorSettings.IndentationGuides, SettingScopes.User), "The user has the value, since the project does not set it.");
		Assert.IsFalse(settings.IsSet(EditorSettings.IndentationGuides, SettingScopes.Project), "The project file is not touched.");
		Assert.IsFalse(settings.Get(EditorSettings.IndentationGuides));
	});

	[TestMethod]
	public void RenderWhitespace_WritesItsTwoSettingsInOneWrite_AndTheEditorsApplyThemOnce() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Brackets.txt");
		var settings = studio.Services.GetRequiredService<ISettings>();
		var editorSettings = studio.Services.GetRequiredService<EditorSettingsService>();
		int applied = 0;
		int writes = 0;

		editorSettings.Changed += (_, _) => applied++;
		settings.SettingChanged += (_, e) =>
		{
			if (e.Id is "editor.visualSpaces" or "editor.visualTabs")
				writes++;
		};

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleRenderWhitespace));
		await WpfTestHost.WaitUntilAsync(() => view.Editor.Options.ShowSpaces && view.Editor.Options.ShowTabs, "the whitespace to show");
		await Task.Delay(200);

		Assert.AreEqual(2, writes, "Both settings changed.");
		Assert.AreEqual(1, applied, "The editors read the settings once: the two settings came in one write.");
		Assert.IsTrue(settings.Get(EditorSettings.VisualSpaces) && settings.Get(EditorSettings.VisualTabs));
	});

	[TestMethod]
	public void AToggleWhoseWriteFails_IsLoggedAndReportedToTheUser_AndChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);
		var warnings = new CapturingLoggerProvider();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: Seed,
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddSingleton<ILoggerProvider>(warnings);
			});

		var settings = studio.Services.GetRequiredService<ISettings>();

		// The file of the settings exists, and another program holds it, so the write cannot replace it.
		_ = await settings.SetValueAsync(EditorSettings.TabSize, 3);

		string file = Path.Combine(studio.UserFolder, "settings.json");

		using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleWordWrap));
		}

		Assert.IsFalse(settings.Get(EditorSettings.WordWrap), "Nothing changed.");
		Assert.AreEqual(1, messages.Questions.Count, "The user was told.");
		StringAssert.Contains(messages.Questions[0].Message, "Word wrap");
		Assert.IsTrue(warnings.Warnings.Any(static warning => warning.Contains("editor.wordWrap", StringComparison.Ordinal)), "And the log has it.");
	});

	[TestMethod]
	public void TheMinimapToggle_TurnsTheScrollMapOnToo_ForTheMinimapIsDrawnInFrontOfIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Brackets.txt");
		var settings = studio.Services.GetRequiredService<ISettings>();

		// The minimap is on by default: turn it off, then the scroll map.
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleMinimap));
		await WpfTestHost.WaitUntilAsync(() => !view.Overview.IsMinimapShown, "the minimap to go");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleScrollMap));
		await WpfTestHost.WaitUntilAsync(() => view.Overview.Visibility == Visibility.Collapsed, "the scroll map to go");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleMinimap));
		await WpfTestHost.WaitUntilAsync(() => view.Overview.IsMinimapShown, "the minimap to show");

		Assert.IsTrue(settings.Get(EditorSettings.OverviewRuler), "The strip came back with the minimap.");
		Assert.AreEqual(Visibility.Visible, view.Overview.Visibility);

		// Off again: only the minimap goes.
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleMinimap));
		await WpfTestHost.WaitUntilAsync(() => !view.Overview.IsMinimapShown, "the minimap to go");

		Assert.IsTrue(settings.Get(EditorSettings.OverviewRuler));
	});

	[TestMethod]
	public void ShiftAltAndAnArrow_CopiesALine_AndTheColumnSelectionIsLeftToTheEditorOnCtrlShiftAlt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed, configure: static services => services.AddSingleton<IEditorFocusProbe>(new FixedFocus(isEditorFocused: true)));

		ScriptEditorView view = await OpenLinesAsync(studio, "one\ntwo\n", caretLine: 1);
		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		// The focus is in an editor (the probe says so, as the system focus of a window cannot be had in every run of the tests).
		Assert.IsTrue(studio.Provider.GetRequiredService<IEditorFocusProbe>().IsEditorFocused);

		// The chord of VS Code for the column selection belongs to no command, so the editor gets it for its own commands (TombLib.Scripting.Wpf binds them there).
		foreach (KeyCode key in new[] { KeyCode.Up, KeyCode.Down, KeyCode.Left, KeyCode.Right })
		{
			Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(new KeyPress(key, null, KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Alt)), $"Ctrl+Shift+Alt+{key}");
		}

		// Shift+Alt and the arrow keys are the copy of a line, as in VS Code.
		Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(new KeyPress(KeyCode.Down, null, KeyModifiers.Shift | KeyModifiers.Alt)));

		await WpfTestHost.WaitUntilAsync(() => TextOf(view) == "one\none\ntwo\n", "Shift+Alt+Down to copy the line");
	});

	private sealed class FixedFocus(bool isEditorFocused) : IEditorFocusProbe
	{
		public bool IsEditorFocused => isEditorFocused;
	}

	private sealed class CapturingLoggerProvider : ILoggerProvider
	{
		public List<string> Warnings { get; } = [];

		public ILogger CreateLogger(string categoryName)
			=> new CapturingLogger(Warnings);

		public void Dispose()
		{ }

		private sealed class CapturingLogger(List<string> warnings) : ILogger
		{
			public IDisposable? BeginScope<TState>(TState state)
				where TState : notnull
				=> null;

			public bool IsEnabled(LogLevel logLevel)
				=> true;

			public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
			{
				if (logLevel >= LogLevel.Warning)
					warnings.Add(formatter(state, exception));
			}
		}
	}

	private static readonly string[] s_lineCommands =
	[
		EditorCommandIds.EditDuplicateLineUp, EditorCommandIds.EditDuplicateLineDown, EditorCommandIds.EditMoveLineUp, EditorCommandIds.EditMoveLineDown,
		EditorCommandIds.EditDeleteLine, EditorCommandIds.EditInsertLineBelow, EditorCommandIds.EditInsertLineAbove, EditorCommandIds.EditJoinLines,
		EditorCommandIds.EditSortLinesAscending, EditorCommandIds.EditSortLinesDescending, EditorCommandIds.EditReverseLines, EditorCommandIds.EditRemoveDuplicateLines,
		EditorCommandIds.EditToggleCase
	];

	[TestMethod]
	public void TheLineCommands_AreUnavailableOnAReadOnlyEditor_WithAReason_AndChangeNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenLinesAsync(studio, "pear\napple\npear\n", caretLine: 2);
		var host = studio.Provider.GetRequiredService<CommandHost>();

		view.Editor.IsReadOnly = true;
		view.Editor.SelectAll();

		string before = view.Editor.Text;

		foreach (string id in s_lineCommands)
		{
			Assert.IsFalse(host.CanRun(id), $"{id} is off on a read-only editor.");

			CommandRunResult result = await host.RunAsync(new CommandRunRequest(id));

			Assert.AreEqual(CommandRunOutcome.Unavailable, result.Outcome, id);
			StringAssert.Contains(result.Message, "read-only", id);
			Assert.AreEqual(before, view.Editor.Text, $"{id} left the text alone.");
		}

		// Go to Bracket changes no text, so a read-only editor keeps it.
		Assert.IsTrue(host.CanRun(EditorCommandIds.EditGoToBracket));

		view.Editor.IsReadOnly = false;

		Assert.IsTrue(host.CanRun(EditorCommandIds.EditDeleteLine), "The same editor can use them again once it can be changed.");
	});

	[TestMethod]
	public void TrimAndReindent_AreUnavailableOnAReadOnlyEditor_WithTheReasonOfTheLineCommands_AndChangeNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenLinesAsync(studio, "pear   \napple\t\npear\n", caretLine: 2);
		var host = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsTrue(host.CanRun(StudioCommandIds.DocumentTrimTrailingWhitespace), "A text that can be changed is trimmed.");

		view.Editor.IsReadOnly = true;

		string before = view.Editor.Text;

		Assert.IsFalse(host.CanRun(StudioCommandIds.DocumentTrimTrailingWhitespace), "Trim is off on a read-only editor.");

		CommandRunResult result = await host.RunAsync(new CommandRunRequest(StudioCommandIds.DocumentTrimTrailingWhitespace));

		Assert.AreEqual(CommandRunOutcome.Unavailable, result.Outcome);
		StringAssert.Contains(result.Message, "read-only");
		Assert.AreEqual(before, view.Editor.Text, "Trim left the text alone.");

		// A text file has no formatter at all, so Format Document is not supported there (the menus hide it) and says so before it says that the editor is read-only.
		Assert.IsFalse(host.CanRun(StudioCommandIds.DocumentReindent));

		CommandRunResult reindent = await host.RunAsync(new CommandRunRequest(StudioCommandIds.DocumentReindent));

		Assert.AreEqual(CommandRunOutcome.Unavailable, reindent.Outcome);
		StringAssert.Contains(reindent.Message, "not supported");
		Assert.AreEqual(before, view.Editor.Text, "Format Document left the text alone.");

		view.Editor.IsReadOnly = false;

		Assert.IsTrue(host.CanRun(StudioCommandIds.DocumentTrimTrailingWhitespace), "The same editor is trimmed again once it can be changed.");

		CommandRunResult trimmed = await host.RunAsync(new CommandRunRequest(StudioCommandIds.DocumentTrimTrailingWhitespace));

		Assert.AreEqual(CommandRunOutcome.Completed, trimmed.Outcome);
		Assert.AreEqual("pear\napple\npear\n", view.Editor.Text.Replace("\r\n", "\n", StringComparison.Ordinal));
	});

	[TestMethod]
	public void WhileTheFocusIsInTheFindBox_TheKeysOfTheTextBelongToTheBox_AndTheDocumentIsLeftAlone() => WpfTestHost.RunAsync(async () =>
	{
		// The system focus of a window cannot be had in every run of the tests (a program in front of it keeps it), so the focus is read through the seams of the tests: the find box
		// is the focused element, and the router sees an editor with the focus, as it does for the find bar (it is in the editor scope).
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed, configure: static services => services.AddSingleton<IEditorFocusProbe>(new FixedFocus(isEditorFocused: true)));

		ScriptEditorView view = await OpenLinesAsync(studio, "one\ntwo\nthree\n", caretLine: 2);
		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		var host = studio.Provider.GetRequiredService<CommandHost>();
		var availability = studio.Services.GetRequiredService<EditorAvailability>();

		view.OpenFindBar();

		TextBox findBox = view.FindBar.FindVisualDescendant<TextBox>()!;

		availability.FocusedElement = () => findBox;

		string before = view.Editor.Text;

		(KeyCode Key, KeyModifiers Modifiers)[] strokes =
		[
			(KeyCode.Enter, KeyModifiers.Control), (KeyCode.Enter, KeyModifiers.Control | KeyModifiers.Shift), (KeyCode.K, KeyModifiers.Control | KeyModifiers.Shift),
			(KeyCode.Up, KeyModifiers.Alt), (KeyCode.Down, KeyModifiers.Alt), (KeyCode.Up, KeyModifiers.Alt | KeyModifiers.Shift), (KeyCode.Down, KeyModifiers.Alt | KeyModifiers.Shift),
			(KeyCode.Backslash, KeyModifiers.Control | KeyModifiers.Shift)
		];

		foreach ((KeyCode key, KeyModifiers modifiers) in strokes)
		{
			Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(new KeyPress(key, null, modifiers)), $"{modifiers}+{key} is left to the find box.");
			Assert.AreEqual(before, view.Editor.Text, $"{modifiers}+{key} did not touch the document.");
		}

		string[] textCommands = [.. s_lineCommands, EditorCommandIds.EditGoToBracket, EditorCommandIds.DocumentIndentUsingSpaces, EditorCommandIds.DocumentDetectIndentation, EditorCommandIds.DocumentConvertIndentationToTabs];

		foreach (string id in textCommands)
		{
			Assert.IsFalse(host.CanRun(id), $"{id} is off while the find box has the focus.");
			StringAssert.Contains((await host.RunAsync(new CommandRunRequest(id))).Message, "find box", id);
		}

		Assert.AreEqual(before, view.Editor.Text);
		Assert.IsTrue(host.CanRun(EditorCommandIds.ViewToggleWordWrap), "A toggle of the view is a setting and does not care.");

		// The focus back in the text gives the stroke back to the editor.
		availability.FocusedElement = () => view.Editor.TextArea;
		Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(new KeyPress(KeyCode.Enter, null, KeyModifiers.Control)));

		await WpfTestHost.WaitUntilAsync(() => TextOf(view) == "one\ntwo\n\nthree\n", "Ctrl+Enter to open a line below");
	});

	private sealed class SpyCompletion : ICompletionProvider
	{
		private int _requests;

		public int Requests => Volatile.Read(ref _requests);

		public Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
		{
			_ = Interlocked.Increment(ref _requests);

			return Task.FromResult<IReadOnlyList<CompletionItem>>([new CompletionItem("Alpha")]);
		}
	}

	// Parity recheck P1: Ctrl+Space forces the completion list in every language, as it did in the IrisScript, GameFlow and TRX editors of WinForms.
	[TestMethod]
	public void TriggerCompletion_IsOnCtrlSpace_AndAsksTheProviderOfTheActiveEditor() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		Assert.AreEqual("Ctrl+Space", keys.GetDisplayText(EditorCommandIds.EditTriggerCompletion));
		Assert.IsTrue(studio.Provider.GetRequiredService<CommandHost>().CanRun(EditorCommandIds.EditTriggerCompletion), "The script that the studio opens is an editor.");

		ScriptEditorView view = await OpenAsync(studio, "Brackets.txt");
		SpyCompletion spy = new();

		view.Attach(view.DocumentUri!, view.Features! with { Completion = spy });
		view.Editor.CaretOffset = 2;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.EditTriggerCompletion));

		await WpfTestHost.WaitUntilAsync(() => spy.Requests > 0, "the provider of the editor is asked");

		_ = await studio.Services.GetRequiredService<DocumentSession>().Closer.CloseAllAsync();

		Assert.IsFalse(studio.Provider.GetRequiredService<CommandHost>().CanRun(EditorCommandIds.EditTriggerCompletion));
	});
}
