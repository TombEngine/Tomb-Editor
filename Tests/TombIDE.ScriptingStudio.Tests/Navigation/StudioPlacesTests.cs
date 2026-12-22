using ICSharpCode.AvalonEdit.Document;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.QuickPick;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Palette;

namespace TombIDE.ScriptingStudio.Tests.Navigation;

/// <summary>
/// A studio that a shell hosts (the new TombIDE): it makes no palette popup, no command center box and no Back and Forward, its palette commands open the Quick Pick of the host, and it reports
/// where the user is to the host, which keeps the one history. The places carry an anchor, so a place is still the place after lines were added above it.
/// </summary>
[TestClass]
public class StudioPlacesTests
{
	private static string Text => string.Concat(Enumerable.Range(1, 80).Select(static line => $"line {line}\r\n"));

	private static Task<StudioHarness> StartAsync(RecordingLink? link, bool isShellHosted = true)
		=> StudioHarness.StartAsync(
			seed: studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), Text);
				File.WriteAllText(Path.Combine(studio.Root, "Notes.txt"), Text);
			},
			configure: services =>
			{
				if (isShellHosted)
					services.AddSingleton(StudioShellHosting.Shell);
			},
			beforeSteps: studio =>
			{
				if (link is not null)
					studio.Services.GetRequiredService<ProjectScope>().AttachShell(link);
			});

	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	[TestMethod]
	public void AShellHostedStudioHasNeitherTheBoxNorThePopupNorBackAndForward() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new RecordingLink());

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		Assert.IsNull(studio.View.CommandCenter, "The title bar of the shell has the Command Center.");
		Assert.IsNull(studio.View.Palette, "The Quick Pick of the title bar shows what the palette lists.");
		Assert.IsFalse(commands.Catalog.Descriptors.Any(static descriptor => descriptor.Id is StudioCommandIds.NavigationBack or StudioCommandIds.NavigationForward), "The history is the shell's.");
		Assert.IsTrue(commands.Catalog.Descriptors.Any(static descriptor => descriptor.Id == StudioCommandIds.NavigationLastEdit), "Go to Last Edit Location stays.");
		Assert.AreEqual(0, keys.Service.GetBindings(StudioCommandIds.NavigationBack).Count);
		Assert.AreEqual(0, keys.Service.GetBindings(StudioCommandIds.NavigationForward).Count);
		Assert.AreNotEqual(0, keys.Service.GetBindings(StudioCommandIds.NavigationLastEdit).Count, "Ctrl+K Ctrl+Q stays.");
	});

	[TestMethod]
	public void AStandaloneStudioKeepsItsOwnBoxPopupAndBackAndForward() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(link: null, isShellHosted: false);

		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsNotNull(studio.View.CommandCenter);
		Assert.IsNotNull(studio.View.Palette);
		Assert.IsTrue(commands.Catalog.Descriptors.Any(static descriptor => descriptor.Id == StudioCommandIds.NavigationBack));
		Assert.IsTrue(commands.Catalog.Descriptors.Any(static descriptor => descriptor.Id == StudioCommandIds.NavigationForward));
	});

	[TestMethod]
	public void ThePaletteCommandsOpenTheQuickPickOfTheHostInTheirMode() => WpfTestHost.RunAsync(async () =>
	{
		var link = new RecordingLink();

		await using StudioHarness studio = await StartAsync(link);

		var palette = studio.Services.GetRequiredService<PaletteHost>();

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, PaletteModes.Files.CommandId));
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, PaletteModes.Commands.CommandId));
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, PaletteModes.Line.CommandId));
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, PaletteModes.DocumentSymbols.CommandId));
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, PaletteModes.WorkspaceSymbols.CommandId));

		CollectionAssert.AreEqual(new[] { string.Empty, ">", ":", "@", "#" }, link.Opened);
		Assert.IsFalse(palette.IsOpen, "The studio opened no palette of its own.");
	});

	[TestMethod]
	public void TheModesOfTheStudioAreTheOnesThatTheHostComposes() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new RecordingLink());

		string[] prefixes = [.. studio.Services.GetRequiredService<PaletteHost>().GetModes().Select(static mode => mode.Prefix ?? mode.Provider.Prefix)];

		foreach (string prefix in new[] { string.Empty, ">", "@", "@:", ":", "#", "edt ", "%", "tab " })
			CollectionAssert.Contains(prefixes, prefix);
	});

	[TestMethod]
	public void AJumpIsReportedAtOnceWithTheLineOfItsTarget() => WpfTestHost.RunAsync(async () =>
	{
		var link = new RecordingLink();

		await using StudioHarness studio = await StartAsync(link);

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		string notes = Path.Combine(studio.Root, "Notes.txt");

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(notes, 49));

		StudioPlace place = link.Places[^1];

		Assert.AreEqual("Notes.txt", Path.GetFileName(place.Document));
		Assert.AreEqual(50, place.Line);
		Assert.IsNotNull(place.Token);
	});

	[TestMethod]
	public void ATabSwitchIsReportedOnceAndTheSamePlaceTwiceIsNot() => WpfTestHost.RunAsync(async () =>
	{
		var link = new RecordingLink();

		await using StudioHarness studio = await StartAsync(link);

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string notes = Path.Combine(studio.Root, "Notes.txt");

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(notes, 9));

		int reported = link.Places.Count;

		EditorTab script = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Script.txt");

		documents.Layout.Activate(script);

		Assert.AreEqual(reported + 1, link.Places.Count, "Showing the other tab is a move.");
		Assert.AreEqual("Script.txt", Path.GetFileName(link.Places[^1].Document));

		studio.Services.GetRequiredService<StudioPlaces>().ReportNow();

		Assert.AreEqual(reported + 1, link.Places.Count, "The place that the host has is not reported again.");
	});

	[TestMethod]
	public void TheCaretIsReportedWhenItRests() => WpfTestHost.RunAsync(async () =>
	{
		var link = new RecordingLink();

		await using StudioHarness studio = await StartAsync(link);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		int before = link.Places.Count;

		documents.ActiveView!.Editor.CaretOffset = documents.ActiveView.Editor.Document.GetLineByNumber(60).Offset;

		Assert.AreEqual(before, link.Places.Count, "The caret has not rested yet.");

		await WpfTestHost.WaitUntilAsync(() => link.Places.Count > before && link.Places[^1].Line == 60, "the caret that rested to be reported");
	});

	[TestMethod]
	public void ACaretThatMovedAMomentAgoIsReportedAtOnceWhenTheHostCommitsIt() => WpfTestHost.RunAsync(async () =>
	{
		var link = new RecordingLink();

		await using StudioHarness studio = await StartAsync(link);

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		documents.ActiveView!.Editor.CaretOffset = documents.ActiveView.Editor.Document.GetLineByNumber(70).Offset;

		// The host asks before the caret rested: the place is reported now, and the wait that was running reports nothing more.
		studio.Services.GetRequiredService<StudioPlaces>().ReportNow();

		Assert.AreEqual(70, link.Places[^1].Line);

		int reported = link.Places.Count;

		await Task.Delay(StudioPlaces.Delay + TimeSpan.FromMilliseconds(400));

		Assert.AreEqual(reported, link.Places.Count, "The wait was canceled by the commit.");
	});

	[TestMethod]
	public void AShowThatTheHostCanceledDoesNotMoveTheStudio() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new RecordingLink());

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var places = studio.Services.GetRequiredService<StudioPlaces>();
		string notes = Path.Combine(studio.Root, "Notes.txt");
		using var cancellation = new CancellationTokenSource();

		cancellation.Cancel();

		bool wasCanceled = false;

		try
		{
			_ = await places.ShowAsync(new StudioPlace(notes, 33), cancellation.Token);
		}
		catch (OperationCanceledException)
		{
			wasCanceled = true;
		}

		Assert.IsTrue(wasCanceled, "A show that the host replaced ends with a cancellation.");
		Assert.AreEqual("Script.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!), "The tab that the user is in did not change.");
	});

	[TestMethod]
	public void WhenTheStudioStopsEveryTokenLetsGoOfItsTextAndKeepsItsLine() => WpfTestHost.RunAsync(async () =>
	{
		var link = new RecordingLink();

		await using StudioHarness studio = await StartAsync(link);

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		string notes = Path.Combine(studio.Root, "Notes.txt");

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(notes, 24));

		var token = (PlaceToken)link.Places[^1].Token!;

		Assert.IsTrue(token.IsLive);

		// The history of the host keeps the 50 places for as long as the project is open, which outlives a studio that was made again.
		studio.Services.GetRequiredService<StudioPlaces>().Dispose();

		Assert.IsFalse(token.IsLive);
		Assert.IsNull(token.TextDocument, "The token holds neither the text nor the studio.");
		Assert.AreEqual(25, token.Line);
	});

	[TestMethod]
	public void TheKeyboardShortcutsCommandIsInTheHelpMenuOfEveryStudio_AShellHostedOneIncluded() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness hosted = await StartAsync(new RecordingLink());
		await using StudioHarness alone = await StartAsync(link: null, isShellHosted: false);

		foreach (StudioHarness studio in new[] { hosted, alone })
		{
			CommandDescriptor? command = studio.Provider.GetRequiredService<CommandHost>().Catalog.Descriptors.SingleOrDefault(static descriptor => descriptor.Id == StudioCommandIds.OptionsKeyboardShortcuts);

			Assert.IsNotNull(command, "The command opens the Options window of the studio on the shortcuts page, whoever hosts the studio.");
			Assert.AreEqual("Help", command.MenuPlacement?.Container);
			Assert.AreEqual('K', command.AccessKey);
		}
	});

	[TestMethod]
	public void AShellHostedStudioIsLinkedToTheShellAndAStandaloneOneCannotBe() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness hosted = await StartAsync(new RecordingLink());
		await using StudioHarness alone = await StartAsync(link: null, isShellHosted: false);

		Assert.IsTrue(hosted.Services.GetRequiredService<ProjectScope>().IsShellHosted);
		Assert.IsNotNull(hosted.Services.GetRequiredService<ProjectScope>().ShellLink);

		var standalone = alone.Services.GetRequiredService<ProjectScope>();

		Assert.IsFalse(standalone.IsShellHosted);
		Assert.IsNull(standalone.ShellLink);
		Assert.ThrowsException<InvalidOperationException>(() => standalone.AttachShell(new RecordingLink()), "One fact, one switch: a link cannot make a standalone studio shell hosted.");
	});

	[TestMethod]
	public void APlaceFollowsTheTextWhenLinesAreAddedAboveIt() => WpfTestHost.RunAsync(async () =>
	{
		var link = new RecordingLink();

		await using StudioHarness studio = await StartAsync(link);

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var places = studio.Services.GetRequiredService<StudioPlaces>();
		string notes = Path.Combine(studio.Root, "Notes.txt");

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(notes, 39));

		StudioPlace place = link.Places[^1];

		Assert.AreEqual(40, place.Line);

		// The user leaves, and 12 lines are added at the top of the notes.
		_ = await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.ScriptFolder, "Script.txt")));

		EditorTab notesTab = documents.Layout.FindTab(DocumentUri.FromLocalPath(notes))!;
		TextDocument text = DocumentSession.GetView(notesTab)!.Editor.Document;

		text.Insert(0, string.Concat(Enumerable.Repeat("added\r\n", 12)));

		StudioPlace? shown = await places.ShowAsync(place);

		Assert.IsNotNull(shown);
		Assert.AreEqual(52, shown.Line, "The place that was line 40 is line 52 now.");
		Assert.AreEqual("Notes.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));
		Assert.AreEqual(52, documents.ActiveView!.Editor.TextArea.Caret.Line);
		Assert.AreSame(place.Token, shown.Token, "The anchor still follows the text, so the token stays.");
	});

	[TestMethod]
	public void AClosedDocumentIsOpenedAgainAtTheLineThatItsPlaceHad() => WpfTestHost.RunAsync(async () =>
	{
		var link = new RecordingLink();

		await using StudioHarness studio = await StartAsync(link);

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var places = studio.Services.GetRequiredService<StudioPlaces>();
		string notes = Path.Combine(studio.Root, "Notes.txt");

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(notes, 29));

		StudioPlace place = link.Places[^1];

		_ = await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.ScriptFolder, "Script.txt")));

		EditorTab notesTab = documents.Layout.FindTab(DocumentUri.FromLocalPath(notes))!;

		Assert.IsTrue((await documents.Closer.CloseAsync(notesTab)).Succeeded);
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(notes)));

		StudioPlace? shown = await places.ShowAsync(place);

		Assert.IsNotNull(shown);
		Assert.AreEqual(30, shown.Line, "The document closed, so the place is its line.");
		Assert.AreEqual("Notes.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));
		Assert.AreEqual(30, documents.ActiveView!.Editor.TextArea.Caret.Line);
		Assert.AreNotSame(place.Token, shown.Token, "The reopened text has an anchor of its own.");
	});

	[TestMethod]
	public void APlaceInADeletedFileCannotBeShown() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new RecordingLink());

		StudioPlace? shown = await studio.Services.GetRequiredService<StudioPlaces>().ShowAsync(new StudioPlace(Path.Combine(studio.Root, "Gone.txt"), 4));

		Assert.IsNull(shown);
	});

	[TestMethod]
	public void APlaceOfAnotherStudioIsItsLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new RecordingLink());

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string notes = Path.Combine(studio.Root, "Notes.txt");
		var foreign = new PlaceToken(new object(), notes, new TextDocument(Text), 0);

		StudioPlace? shown = await studio.Services.GetRequiredService<StudioPlaces>().ShowAsync(new StudioPlace(notes, 33, foreign));

		Assert.AreEqual(33, shown?.Line, "A token that a studio that stopped made says nothing about this one.");
		Assert.AreEqual(33, documents.ActiveView!.Editor.TextArea.Caret.Line);
	});

	[TestMethod]
	public void AStudioWithNoLinkReportsNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(link: null, isShellHosted: false);

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var places = studio.Services.GetRequiredService<StudioPlaces>();

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(Path.Combine(studio.Root, "Notes.txt"), 5));

		places.ReportNow();

		Assert.IsNull(studio.Services.GetRequiredService<ProjectScope>().ShellLink);
		Assert.AreEqual("Notes.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!), "The jump itself works.");

	});

	[TestMethod]
	public void TheAnchorOfAPlaceMovesWithEditsAndKeepsItsLineOnceItLetsGo()
	{
		var text = new TextDocument(Text);
		var token = new PlaceToken(new object(), "C:\\a.txt", text, text.GetLineByNumber(20).Offset);

		Assert.AreEqual(20, token.Line);
		Assert.IsTrue(token.IsLive);

		text.Insert(0, "one\r\ntwo\r\n");

		Assert.IsTrue(token.Refresh());
		Assert.AreEqual(22, token.Line);

		token.Detach();
		text.Insert(0, "three\r\n");

		Assert.IsFalse(token.IsLive);
		Assert.IsFalse(token.Refresh());
		Assert.AreEqual(22, token.Line, "A detached place is the line that it had.");
	}

	[TestMethod]
	public void APlaceWhoseLineIsDeletedMovesToTheStartOfTheDeletedText()
	{
		var text = new TextDocument(Text);
		var token = new PlaceToken(new object(), "C:\\a.txt", text, text.GetLineByNumber(10).Offset);

		text.Remove(text.GetLineByNumber(5).Offset, text.GetLineByNumber(30).Offset - text.GetLineByNumber(5).Offset);

		Assert.IsTrue(token.Refresh(), "The anchor survives the deletion of its line.");
		Assert.AreEqual(5, token.Line, "The place is where the deleted block was, not a line that is somewhere else now.");
		Assert.AreEqual(5, token.CurrentLine);
	}

	private sealed class RecordingLink : IScriptingStudioShellLink
	{
		public List<string> Opened { get; } = [];

		public List<StudioPlace> Places { get; } = [];

		public void OpenQuickPick(string text)
			=> Opened.Add(text);

		public void ReportPlace(StudioPlace place)
			=> Places.Add(place);

		public string? RefuseBuild()
			=> null;
	}
}
