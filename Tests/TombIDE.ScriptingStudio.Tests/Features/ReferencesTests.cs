using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.References;
using TombIDE.ScriptingStudio.Languages.Lua;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.LevelData;
using TombLib.Scripting.Tests;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// Find All References and Rename Symbol (phase 7, T47g): the grouped list of the references, the commands and their availability, and a rename that asks for the new
/// name, asks again only when it reaches other files, and is one undo step.
/// </summary>
[TestClass]
public class ReferencesTests
{
	private static Task<StudioHarness> StartAsync(List<LanguageProvider> created, ScriptedMessageBox? messages = null)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Strings.lua"), "function OnStart() end\r\nOnStart()\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Level.lua"), "local x = OnStart\r\n");
			},
			configure: services =>
			{
				services.AddSingleton(new LuaServerOverride(binding =>
				{
					var provider = new LanguageProvider(binding.BindingRoot);

					created.Add(provider);

					return provider;
				}));

				if (messages is not null)
					services.AddSingleton<IMessageBoxService>(messages);
			},
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "NotThere.lua",
			hasLanguageFile: false);

	private static string Path_(StudioHarness studio, string name)
		=> Path.Combine(studio.ScriptFolder, name);

	[TestMethod]
	public void TheReferences_AreListedByFile_WithTheLineOfEachPlace_AndAnEntryGoesThere() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<LanguageProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferencesViewModel>();
		var view = DocumentSession.GetView(await documents.OpenAsync(Path_(studio, "Strings.lua")))!;

		view.Editor.CaretOffset = 10;
		_ = await documents.OpenAsync(Path_(studio, "Strings.lua"));

		bool shown = false;

		references.ShowRequested += (_, _) => shown = true;

		await references.FindAsync(view);

		Assert.IsTrue(shown, "The pane is shown.");

		WpfTestHost.Flush();

		LayoutAnchorable pane = studio.Services.GetRequiredService<StudioLayoutService>().Dock!.Manager.Layout.Descendents().OfType<LayoutAnchorable>()
			.Single(static candidate => candidate.ContentId == StudioPaneIds.References);

		Assert.IsTrue(pane.IsSelected && pane.IsActive, "The command that shows the references moves the focus into the pane.");
		CollectionAssert.AreEqual(new[] { "Level.lua", "Strings.lua" }, references.Tree.Roots.Select(static root => root.Label).ToArray());
		Assert.AreEqual("1: local x = OnStart", references.Tree.Roots[0].Children[0].Label);
		Assert.AreEqual("2", references.Tree.Roots[1].Badge);
		StringAssert.Contains(references.Status, "3 references in 2 files");
		Assert.AreEqual("OnStart", references.Symbol);
		Assert.IsFalse(references.IsEmpty);

		await references.NavigateAsync(references.Tree.Roots[0].Children[0]);

		Assert.AreEqual("Level.lua", Path.GetFileName(documents.ActiveView!.DocumentUri!.LocalPath));
	});

	[TestMethod]
	public void TheLinkOfTheHoverCard_ListsTheReferencesOfTheItemUnderThePointer_NotOfTheCaret_AndShowsTheKeysOfTheCommands() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<LanguageProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferencesViewModel>();
		ScriptEditorView? view = DocumentSession.GetView(await documents.OpenAsync(Path_(studio, "Strings.lua")));
		var shortcut = documents.HoverActionShortcut;
		var findAt = documents.FindReferencesAtHandler;

		Assert.IsNotNull(view);
		Assert.IsNotNull(view.DocumentUri);
		Assert.IsNotNull(findAt, "The references slice answers the link of the hover card.");
		Assert.IsNotNull(shortcut, "The keys of the commands stand beside the links.");

		int pointer = view.Editor.Text.LastIndexOf("OnStart()", StringComparison.Ordinal) + 2;

		// The caret rests on the keyword at the start; the pointer is over the call on the second line.
		view.Editor.CaretOffset = 0;

		Assert.AreEqual("F12", shortcut(ScriptHoverAction.GoToDefinition));
		Assert.AreEqual("Shift+F12", shortcut(ScriptHoverAction.FindReferences));

		await findAt(view.DocumentUri, pointer, CancellationToken.None);

		Assert.AreEqual("OnStart", references.Symbol, "The word under the pointer, not the word at the caret (the keyword).");
		Assert.AreEqual(pointer, created[0].ReferenceOffsets.Last(), "The language was asked about the offset of the pointer.");
		Assert.AreEqual(0, view.Editor.CaretOffset, "The caret stays where it was.");
		Assert.IsFalse(references.IsEmpty);
	});

	[TestMethod]
	public void TheEmptyTextOfTheReferencesPane_NamesTheKeysOfTheCommand_AndFollowsARebind() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync([]);

		var references = studio.Services.GetRequiredService<ReferencesViewModel>();
		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		System.Collections.Concurrent.ConcurrentQueue<string?> changed = [];

		references.PropertyChanged += (_, e) => changed.Enqueue(e.PropertyName);

		StringAssert.Contains(references.EmptyText, "Shift+F12");

		_ = await keys.Service.ApplyAsync(StudioCommandIds.EditFindReferences, [new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.Control))], KeyBindingConflictPolicy.Replace);

		await WpfTestHost.WaitUntilAsync(() => changed.Contains(nameof(ReferencesViewModel.EmptyText)), because: "the pane to be told that its text changed");

		StringAssert.Contains(references.EmptyText, "Ctrl+F9");
		Assert.IsFalse(references.EmptyText.Contains("Shift+F12", StringComparison.Ordinal));
	});

	[TestMethod]
	public void ANameWithNoReference_SaysSo_AndTheCommandsNeedALanguageThatOffersThem() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<LanguageProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferencesViewModel>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var view = DocumentSession.GetView(await documents.OpenAsync(Path_(studio, "Level.lua")))!;

		Assert.IsTrue(commands.CanRun(StudioCommandIds.EditFindReferences));
		Assert.IsTrue(commands.CanRun(StudioCommandIds.EditRename));

		created[0].NoReferences = true;

		await references.FindAsync(view);

		Assert.IsTrue(references.IsEmpty);
		StringAssert.Contains(references.Status, "No references");

		// A plain text file has no language server: nothing to ask.
		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		Assert.IsFalse(commands.CanRun(StudioCommandIds.EditFindReferences));
		Assert.IsFalse(commands.CanRun(StudioCommandIds.EditRename));
	});

	[TestMethod]
	public void ARename_AsksForTheName_AsksAgainOnlyWhenItReachesOtherFiles_AndIsOneUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes);

		messages.EnqueuePrompt(MessageBoxOutcome.OK, "OnLoop");

		var created = new List<LanguageProvider>();

		await using StudioHarness studio = await StartAsync(created, messages);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferencesViewModel>();
		var strings = (await documents.OpenAsync(Path_(studio, "Strings.lua")))!;
		var level = await documents.OpenAsync(Path_(studio, "Level.lua"));
		var view = DocumentSession.GetView(strings)!;

		await references.RenameAsync(view);

		Assert.AreEqual("OnStart", messages.Questions[0].InitialValue, "The prompt starts with the name that the language gave.");
		Assert.IsNotNull(messages.Questions[0].Validation!(string.Empty), "An empty name is refused.");
		Assert.IsNotNull(messages.Questions[0].Validation!("OnStart"), "So is the name it has.");
		Assert.IsNull(messages.Questions[0].Validation!("OnLoop"));
		StringAssert.Contains(messages.Questions[1].Message, "3 places in 2 files");

		Assert.IsTrue(view.Editor.Text.StartsWith("function OnLoop()", StringComparison.Ordinal));
		Assert.IsTrue(DocumentSession.GetView(level)!.Editor.Text.Contains("OnLoop", StringComparison.Ordinal));

		// One undo takes the whole rename back, in both documents.
		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(strings.DocumentUri));

		Assert.IsTrue(view.Editor.Text.StartsWith("function OnStart()", StringComparison.Ordinal));
		Assert.IsTrue(DocumentSession.GetView(level)!.Editor.Text.Contains("OnStart", StringComparison.Ordinal));
	});

	[TestMethod]
	public void ARenameInTheActiveDocumentOnly_AsksNoSecondQuestion_AndACancelledPromptChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueuePrompt(MessageBoxOutcome.Cancel, null);
		messages.EnqueuePrompt(MessageBoxOutcome.OK, "Renamed");

		var created = new List<LanguageProvider>();

		await using StudioHarness studio = await StartAsync(created, messages);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferencesViewModel>();
		var view = DocumentSession.GetView(await documents.OpenAsync(Path_(studio, "Level.lua")))!;

		created[0].RenameOnlyThisDocument = true;

		await references.RenameAsync(view);

		Assert.AreEqual(1, messages.Questions.Count, "A cancelled prompt ends it.");
		Assert.AreEqual("local x = OnStart\r\n", view.Editor.Text);

		await references.RenameAsync(view);

		Assert.AreEqual(2, messages.Questions.Count, "One prompt for the name, and no confirmation: the edit stays in the document.");
		Assert.AreEqual("local x = Renamed\r\n", view.Editor.Text);
	});

	/// <summary>A language server that knows three references to OnStart, in two files, and renames them all.</summary>
	internal sealed class LanguageProvider(string root) : FakeLanguageServerFeatureProvider, IRenameProvider
	{
		public string Root { get; } = root;

		public bool NoReferences { get; set; }

		public bool RenameOnlyThisDocument { get; set; }

		public List<int> ReferenceOffsets { get; } = [];

		public override Task<IReadOnlyList<ReferenceLocation>> GetReferencesAsync(ReferenceRequest request, CancellationToken cancellationToken = default)
		{
			ReferenceOffsets.Add(request.SymbolOffset);

			if (NoReferences)
				return Task.FromResult<IReadOnlyList<ReferenceLocation>>([]);

			string folder = System.IO.Path.GetDirectoryName(request.DocumentUri.LocalPath)!;

			return Task.FromResult<IReadOnlyList<ReferenceLocation>>(
			[
				new ReferenceLocation(DocumentUri.FromLocalPath(System.IO.Path.Combine(folder, "Strings.lua")), new TextPositionRange(new TextPosition(0, 9), new TextPosition(0, 16))),
				new ReferenceLocation(DocumentUri.FromLocalPath(System.IO.Path.Combine(folder, "Strings.lua")), new TextPositionRange(new TextPosition(1, 0), new TextPosition(1, 7))),
				new ReferenceLocation(DocumentUri.FromLocalPath(System.IO.Path.Combine(folder, "Level.lua")), new TextPositionRange(new TextPosition(0, 10), new TextPosition(0, 17)))
			]);
		}

		Task<RenamePreparationResult> IRenameProvider.PrepareRenameAsync(RenamePreparationRequest request, CancellationToken cancellationToken)
			=> Task.FromResult(RenamePreparationResult.Renameable(new RenamePreparation(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 7)), "OnStart")));

		public override Task<RenameResult> GetRenameEditsAsync(RenameRequest request, CancellationToken cancellationToken = default)
		{
			string folder = System.IO.Path.GetDirectoryName(request.DocumentUri.LocalPath)!;
			DocumentUri strings = DocumentUri.FromLocalPath(System.IO.Path.Combine(folder, "Strings.lua"));
			DocumentUri level = DocumentUri.FromLocalPath(System.IO.Path.Combine(folder, "Level.lua"));

			var levelEdit = new TextDocumentEdit(level, [new TextEdit(new TextPositionRange(new TextPosition(0, 10), new TextPosition(0, 17)), request.NewName)]);

			if (RenameOnlyThisDocument)
				return Task.FromResult(RenameResult.Edited(new WorkspaceEdit([levelEdit])));

			return Task.FromResult(RenameResult.Edited(new WorkspaceEdit(
			[
				new TextDocumentEdit(strings, [
					new TextEdit(new TextPositionRange(new TextPosition(0, 9), new TextPosition(0, 16)), request.NewName),
					new TextEdit(new TextPositionRange(new TextPosition(1, 0), new TextPosition(1, 7)), request.NewName)]),
				levelEdit
			])));
		}

		public override void Dispose()
		{ }

		public override ValueTask DisposeAsync()
			=> ValueTask.CompletedTask;
	}

	[TestMethod]
	public void TheHeader_NamesTheSymbolAndCountsThePlaces_WithTheSingularForms_AndClearEmptiesIt() => WpfTestHost.RunAsync(async () =>
	{
		var created = new List<LanguageProvider>();

		await using StudioHarness studio = await StartAsync(created);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<ReferencesViewModel>();
		var view = DocumentSession.GetView(await documents.OpenAsync(Path_(studio, "Strings.lua")))!;

		view.Editor.CaretOffset = 10;

		await references.FindAsync(view);

		Assert.AreEqual("OnStart", references.Symbol);
		Assert.AreEqual("3 references in 2 files", references.Status);

		// Delete removes a place, and the header counts what is left.
		references.Tree.Select(references.Tree.Rows[1]);
		references.Tree.DismissCommand.Execute(null);

		Assert.AreEqual("2 references in 1 file", references.Status, "Level.lua had one place, so the file goes with it.");

		references.ClearCommand.Execute(null);

		Assert.IsTrue(references.IsEmpty);
		Assert.AreEqual(string.Empty, references.Symbol);
		Assert.AreEqual(0, references.Tree.Rows.Count);
	});
}
