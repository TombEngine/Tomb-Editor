using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Navigation;

/// <summary>
/// The navigation service and its target (plan 2.5, phase 5): one way to jump, which opens the file, puts the caret and selection at the
/// target and records the place the user leaves.
/// </summary>
[TestClass]
public class NavigationServiceTests
{
	private static string Text => string.Concat(Enumerable.Range(1, 50).Select(static line => $"line {line}\r\n"));

	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(seed: studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), Text);
			File.WriteAllText(Path.Combine(studio.Root, "Notes.txt"), Text);
		});

	[TestMethod]
	public void AJumpOpensTheFileAndSelectsTheRange() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		bool went = await navigation.GoToAsync(NavigationTarget.ForPosition(Path.Combine(studio.Root, "Notes.txt"), line: 9, character: 2, length: 4));

		Assert.IsTrue(went);
		Assert.AreEqual("Notes.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));

		var editor = documents.ActiveView!.Editor;

		Assert.AreEqual(editor.Document.GetLineByNumber(10).Offset + 2, editor.SelectionStart);
		Assert.AreEqual(4, editor.SelectionLength);
	});

	[TestMethod]
	public void ATargetWithNoRangeShowsTheStartAndAnOpenTabIsShownNotDuplicated() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string notes = Path.Combine(studio.Root, "Notes.txt");

		Assert.IsTrue(await navigation.GoToAsync(NavigationTarget.ForFile(notes)));
		Assert.AreEqual(0, documents.ActiveView!.Editor.CaretOffset);

		// Back in the main script, then to the notes again: the tab that exists is shown.
		Assert.IsTrue(await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.ScriptFolder, "Script.txt"))));
		Assert.IsTrue(await navigation.GoToAsync(NavigationTarget.ForPosition(notes, 3)));

		Assert.AreEqual(2, documents.Layout.Groups.Sum(static group => group.Tabs.Count));
		Assert.AreEqual("Notes.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));
	});

	[TestMethod]
	public void APositionThatNamesTextThatIsGone_IsClamped() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.IsTrue(await navigation.GoToAsync(NavigationTarget.ForPosition(Path.Combine(studio.Root, "Notes.txt"), line: 9999, character: 9999, length: 50)));

		Assert.AreEqual(documents.ActiveView!.Editor.Document.TextLength, documents.ActiveView.Editor.CaretOffset);
	});

	[TestMethod]
	public void AMissingFileMakesNoJumpAndLeavesTheHistoryAlone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		bool went = await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.Root, "gone.txt")));

		Assert.IsFalse(went);
		Assert.IsFalse(documents.History.CanGoBack);
		Assert.AreEqual("Script.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));
	});

	// Parity recheck P17 (review S6): F5 on an #INCLUDE of a missing file said "Couldn't find the target file." in WinForms. The link that the user opens says it, naming the path;
	// the other jumps (an agent, the outline, the problems) fail without a box.
	[TestMethod]
	public void ALinkThatTheUserOpensToAMissingFile_IsSaidInAMessageThatNamesThePath_AndAnotherJumpIsSilent() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string gone = Path.Combine(studio.Root, "gone.txt");

		Assert.IsFalse(await navigation.GoToAsync(NavigationTarget.ForFile(gone)));
		Assert.IsFalse(await navigation.GoToAsync(NavigationTarget.ForFile(gone), new NavigationOptions { Activate = false }));
		await Task.Delay(300);

		Assert.AreEqual(0, messages.Questions.Count, "A jump that is not the opening of a link says nothing.");

		Assert.IsFalse(await documents.Navigation!.OpenLinkAsync(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(gone), CancellationToken.None));

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message");
		StringAssert.Contains(messages.Questions[0].Message, "Couldn't find the target file.");
		StringAssert.Contains(messages.Questions[0].Message, gone);
	});

	[TestMethod]
	public void APreviewJumpReplacesThePreviousPreviewTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		File.WriteAllText(Path.Combine(studio.Root, "Other.txt"), "other");

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.Root, "Notes.txt")), new NavigationOptions(Preview: true));
		_ = await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.Root, "Other.txt")), new NavigationOptions(Preview: true));

		string[] titles = documents.Layout.Groups.SelectMany(static group => group.Tabs).Select(DocumentSession.GetTitle).ToArray();

		CollectionAssert.AreEquivalent(new[] { "Script.txt", "Other.txt" }, titles, "The second preview replaced the first.");
		Assert.IsTrue(documents.Layout.ActiveTab!.IsPreview);
	});

	[TestMethod]
	public void AJumpRecordsThePlaceTheUserLeft() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		documents.ActiveView!.Editor.CaretOffset = documents.ActiveView.Editor.Document.GetLineByNumber(30).Offset;

		Assert.IsFalse(documents.History.CanGoBack);

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(Path.Combine(studio.Root, "Notes.txt"), 2));

		Assert.IsTrue(documents.History.CanGoBack);
	});

	[TestMethod]
	public void TheEditorsReachTheServiceForADefinitionInAnotherFileAndForALink() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string notes = Path.Combine(studio.Root, "Notes.txt");

		Assert.IsNotNull(documents.Navigation, "The service sets itself on the session before the first editor opens.");

		var location = new DefinitionLocation(new TextPositionRange(new TextPosition(4, 1), new TextPosition(4, 5)), Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(notes));

		Assert.IsTrue(await documents.Navigation.NavigateToLocationAsync(location, CancellationToken.None));
		Assert.AreEqual(documents.ActiveView!.Editor.Document.GetLineByNumber(5).Offset + 1, documents.ActiveView.Editor.SelectionStart);

		Assert.IsFalse(await documents.Navigation.OpenLinkAsync(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(Path.Combine(studio.Root, "missing.txt")), CancellationToken.None));
	});

	[TestMethod]
	public void TheHostRequestOpensTheFileOrShowsItsTabWithTheCaretAtTheGivenPlace() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		IScriptingStudioRequests requests = studio.Services.GetRequiredService<ScriptRequestRouter>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string notes = Path.Combine(studio.Root, "Notes.txt");

		Assert.IsTrue(await requests.OpenAtAsync(notes, line: 11, column: 3));
		Assert.AreEqual("Notes.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));
		Assert.AreEqual(documents.ActiveView!.Editor.Document.GetLineByNumber(12).Offset + 3, documents.ActiveView.Editor.CaretOffset, "The caret is at the line and column, which count from 0.");

		// The script again, then the notes again: the tab that exists is shown and the caret goes to the new place.
		Assert.IsTrue(await requests.OpenAtAsync(Path.Combine(studio.ScriptFolder, "Script.txt"), 0, 0));
		Assert.IsTrue(await requests.OpenAtAsync(notes, 4, 0));

		Assert.AreEqual(2, documents.Layout.Groups.Sum(static group => group.Tabs.Count));
		Assert.AreEqual(documents.ActiveView!.Editor.Document.GetLineByNumber(5).Offset, documents.ActiveView.Editor.CaretOffset);

		Assert.IsFalse(await requests.OpenAtAsync(Path.Combine(studio.Root, "gone.txt"), 0, 0), "A file that is not there is not opened.");
	});

	[TestMethod]
	public void TheTargetFactoriesRefuseNegativePositionsAndBlankPaths()
	{
		Assert.ThrowsException<ArgumentOutOfRangeException>(() => NavigationTarget.ForPosition(@"C:\x.txt", -1));
		Assert.ThrowsException<ArgumentException>(() => NavigationTarget.ForFile(" "));

		NavigationTarget target = NavigationTarget.ForPosition(@"C:\x.txt", 2, 3, 4);

		Assert.AreEqual(new TextPositionRange(new TextPosition(2, 3), new TextPosition(2, 7)), target.Range);
		Assert.IsNull(target.Symbol);
	}
}
