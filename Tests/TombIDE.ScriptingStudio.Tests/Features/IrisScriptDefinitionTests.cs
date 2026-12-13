using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Windows;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Languages.Lua;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Tests;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// Go to Definition in an IrisScript document (round 5, F80): F12 and Ctrl+click on an item of the project (a define, an include) go to its place, and on an item of the
/// language (a command, a constant) show its entry of the Script Catalog beside the code. The two gestures answer alike, and a language that has definitions of its own keeps them.
/// </summary>
/// <remarks>
/// A Ctrl+click is run through <see cref="ScriptEditorView.GoToDefinitionAtAsync"/>, the call that the click handler of the editor makes; one test raises the press on the
/// real handler, so a change of the library that the seam does not follow fails there alone.
/// </remarks>
[TestClass]
public class IrisScriptDefinitionTests
{
	private const string Script =
		"[Language]\r\nFile= 0,English.txt\r\n\r\n"
		+ "#INCLUDE \"levels.txt\"\r\n"
		+ "#DEFINE MY_FLAG 5\r\n\r\n"
		+ "[Options]\r\nDefaultWindowsFont= ENABLED\r\n\r\n"
		+ "[Level]\r\nName= First Level\r\nSnow= MY_FLAG\r\nCustomize= CUST_BAR, 5\r\n";

	private sealed class TextBlockRenderer : IReferenceDescriptionRenderer
	{
		public UIElement Render(string text)
			=> new System.Windows.Controls.TextBlock { Text = text };
	}

	private sealed class SilentClipboard : ITextClipboard
	{
		public void SetText(string text)
		{ }
	}

	private sealed class RecordingNavigation : IEditorNavigationHandler
	{
		public List<DefinitionLocation> Locations { get; } = [];

		public Task<bool> NavigateToLocationAsync(DefinitionLocation location, CancellationToken cancellationToken)
		{
			Locations.Add(location);

			return Task.FromResult(true);
		}

		public Task<bool> OpenLinkAsync(DocumentUri target, CancellationToken cancellationToken)
			=> Task.FromResult(false);
	}

	private sealed class DefinitionServer(string root) : FakeLanguageServerFeatureProvider
	{
		public string Root { get; } = root;

		public int HoverCalls { get; private set; }

		public override Task<DefinitionLocation?> GetDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
		{
			string folder = Path.GetDirectoryName(request.DocumentUri.LocalPath) ?? Root;

			return Task.FromResult<DefinitionLocation?>(
				new DefinitionLocation(new TextPositionRange(new TextPosition(0, 9), new TextPosition(0, 16)), DocumentUri.FromLocalPath(Path.Combine(folder, "Strings.lua"))));
		}

		public override Task<HoverInformation?> GetHoverAsync(HoverRequest request, CancellationToken cancellationToken = default)
		{
			HoverCalls++;

			return base.GetHoverAsync(request, cancellationToken);
		}

		public override void Dispose()
		{ }

		public override ValueTask DisposeAsync()
			=> ValueTask.CompletedTask;
	}

	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(
			seed: studio =>
			{
				_ = Directory.CreateDirectory(Path.Combine(studio.Root, "Engine"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), Script);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "levels.txt"), "[Level]\r\nName= Second Level\r\n");
			},
			configure: services =>
			{
				services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua));
				services.AddSingleton<ITextClipboard>(new SilentClipboard());
				services.AddSingleton<IReferenceDescriptionRenderer>(new TextBlockRenderer());
			});

	private static ScriptEditorView ActiveView(DocumentSession documents)
		=> documents.ActiveView ?? throw new InvalidOperationException("No editor is open.");

	private static ScriptEditorView ViewOf(EditorTab? tab)
		=> DocumentSession.GetView(tab) ?? throw new InvalidOperationException("The tab shows no text editor.");

	private static string ActiveFileName(DocumentSession documents)
		=> Path.GetFileName(ActiveView(documents).DocumentUri?.LocalPath);

	// The files that the text editors show; the reference beside the code is no text editor, and it may hold the focus.
	private static string[] OpenFileNames(DocumentSession documents)
		=> [.. documents.Views.Select(static view => Path.GetFileName(view.DocumentUri?.LocalPath)).Order()];

	private static int OffsetOf(ScriptEditorView view, string word, string after = "")
		=> view.Editor.Text.IndexOf(word, after.Length == 0 ? 0 : view.Editor.Text.IndexOf(after, StringComparison.Ordinal), StringComparison.Ordinal);

	private static string? CatalogTitle(StudioHarness studio)
	{
		ReferenceGroupService group = studio.Services.GetRequiredService<ReferenceGroupService>();

		return group.ReferenceGroup is { Tabs.Count: > 0 } tabs && tabs.Tabs[0].Tag is ReferenceTabContent content ? content.Title.TrimEnd('=', ' ') : null;
	}

	[TestMethod]
	public void F12OnADefineUsage_GoesToTheDefineLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		CommandHost commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView view = ActiveView(documents);

		view.Editor.CaretOffset = OffsetOf(view, "MY_FLAG", "Snow=") + 3;

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditGoToDefinition));

		Assert.AreEqual(5, view.Editor.TextArea.Caret.Line, "The caret is on the #DEFINE line.");
		Assert.IsNull(CatalogTitle(studio), "A definition in the project shows no catalog entry.");
	});

	[TestMethod]
	public void CtrlClickOnADefineUsage_GoesToTheDefineLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ScriptEditorView view = ActiveView(studio.Services.GetRequiredService<DocumentSession>());

		Assert.IsTrue(await view.GoToDefinitionAtAsync(OffsetOf(view, "MY_FLAG", "Snow=") + 3));
		Assert.AreEqual(5, view.Editor.TextArea.Caret.Line, "The caret is on the #DEFINE line.");
		Assert.IsNull(CatalogTitle(studio));
	});

	[TestMethod]
	public void F12OnAnIncludedFile_OpensIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		CommandHost commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView view = ActiveView(documents);

		view.Editor.CaretOffset = OffsetOf(view, "levels.txt") + 3;

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditGoToDefinition));

		Assert.AreEqual("levels.txt", ActiveFileName(documents));
	});

	[TestMethod]
	public void F12OnABuiltInCommand_OpensItsCatalogEntryBesideTheCode() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		CommandHost commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView view = ActiveView(documents);

		view.Editor.CaretOffset = OffsetOf(view, "DefaultWindowsFont") + 4;

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditGoToDefinition));

		Assert.AreEqual("DefaultWindowsFont", CatalogTitle(studio));
		CollectionAssert.AreEqual(new[] { "Script.txt" }, OpenFileNames(documents), "The code stays where it was, and no other file opened.");
	});

	[TestMethod]
	public void CtrlClickOnABuiltInCommand_OpensItsCatalogEntryBesideTheCode() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = ActiveView(documents);

		Assert.IsTrue(await view.GoToDefinitionAtAsync(OffsetOf(view, "DefaultWindowsFont") + 4));
		Assert.AreEqual("DefaultWindowsFont", CatalogTitle(studio));
		CollectionAssert.AreEqual(new[] { "Script.txt" }, OpenFileNames(documents));
	});

	// Every kind of item that the language itself defines opens its entry of the Script Catalog, as the WinForms lookup did (F111): a command, a section header, a constant and a
	// directive. The first line of each case is the word, the second the title that the entry shows (a header is listed in brackets, a command with its equals sign).
	[DataTestMethod]
	[DataRow("Options", "", "[Options]")]
	[DataRow("CUST_BAR", "Customize=", "CUST_BAR")]
	[DataRow("#DEFINE", "", "#DEFINE")]
	public void F12AndACtrlClickOnAnItemOfTheLanguage_OpenItsCatalogEntryBesideTheCode(string word, string after, string title) => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		CommandHost commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView view = ActiveView(documents);
		int offset = OffsetOf(view, word, after) + 2;

		view.Editor.CaretOffset = offset;

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditGoToDefinition));

		Assert.AreEqual(title, CatalogTitle(studio), "F12 shows the entry.");
		CollectionAssert.AreEqual(new[] { "Script.txt" }, OpenFileNames(documents), "The code stays where it was, and no other file opened.");

		view.Editor.CaretOffset = 0;

		Assert.IsTrue(await view.GoToDefinitionAtAsync(offset), "A Ctrl+click on the same word is answered the same.");
		Assert.AreEqual(title, CatalogTitle(studio));
	});

	[TestMethod]
	public void CtrlClickOnAWordThatNothingDefines_ShowsNothingAndRaisesNoDialog() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = ActiveView(documents);

		Assert.IsFalse(await view.GoToDefinitionAtAsync(OffsetOf(view, "First Level") + 2));
		Assert.IsNull(CatalogTitle(studio));
		CollectionAssert.AreEqual(new[] { "Script.txt" }, OpenFileNames(documents));
	});

	[TestMethod]
	public void TheRealClickHandler_ClaimsACtrlPress_AndNavigatesLikeTheSeam() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ScriptEditorView view = ActiveView(studio.Services.GetRequiredService<DocumentSession>());

		// The one place that reaches into the click handler of the library: a rename there fails this test and no other.
		Assert.IsTrue(await PointerGesture.CtrlClickAsync(view, OffsetOf(view, "MY_FLAG", "Snow=") + 3), "The editor claims the press.");
		Assert.AreEqual(5, view.Editor.TextArea.Caret.Line);

		Assert.IsTrue(await PointerGesture.CtrlClickAsync(view, OffsetOf(view, "DefaultWindowsFont") + 4));
		Assert.AreEqual("DefaultWindowsFont", CatalogTitle(studio));
	});

	[TestMethod]
	public void OnlyTheLinkOfTheCatalog_GoesToTheLinkOpener_AndEveryOtherLocationToTheNavigation() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		RecordingNavigation navigation = new();
		List<Uri> links = [];

		documents.Navigation = navigation;
		documents.HoverLinkOpener = (link, _) =>
		{
			links.Add(link);

			return Task.FromResult(true);
		};

		var start = new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0));

		_ = await documents.NavigateToLocationAsync(new DefinitionLocation(start, ReferenceUri.Create("catalog", "key")), CancellationToken.None);

		Assert.AreEqual(0, links.Count, "A reference of another scheme is no link of the catalog.");
		Assert.AreEqual(1, navigation.Locations.Count);

		_ = await documents.NavigateToLocationAsync(new DefinitionLocation(start, DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "levels.txt"))), CancellationToken.None);

		Assert.AreEqual(0, links.Count);
		Assert.AreEqual(2, navigation.Locations.Count, "A file goes to the navigation.");

		Assert.IsTrue(DocumentUri.TryParse($"{ReferenceDescriptionService.LinkScheme}://lookup/Legend", FileUriAuthorityPolicy.LocalOnly, out DocumentUri? entry));

		_ = await documents.NavigateToLocationAsync(new DefinitionLocation(start, entry), CancellationToken.None);

		Assert.AreEqual(1, links.Count, "The link of the catalog is opened by the link opener.");
		Assert.AreEqual(2, navigation.Locations.Count);
	});

	[TestMethod]
	public void LuaKeepsItsOwnDefinitions_ForF12AndForACtrlClick_EvenWhenTheCatalogServesEveryLanguage() => WpfTestHost.RunAsync(async () =>
	{
		List<DefinitionServer> servers = [];

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Strings.lua"), "function OnStart() end\r\nOnStart()\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Level.lua"), "local x = OnStart\r\n");
			},
			configure: services =>
			{
				services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.LuaWithUnscopedCatalog));
				services.AddSingleton<ITextClipboard>(new SilentClipboard());
				services.AddSingleton<IReferenceDescriptionRenderer>(new TextBlockRenderer());
				services.AddSingleton(new LuaServerOverride(binding =>
				{
					var server = new DefinitionServer(binding.BindingRoot);

					servers.Add(server);

					return server;
				}));
			},
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "NotThere.lua",
			hasLanguageFile: false);

		DocumentSession documents = studio.Services.GetRequiredService<DocumentSession>();
		CommandHost commands = studio.Provider.GetRequiredService<CommandHost>();
		string level = Path.Combine(studio.ScriptFolder, "Level.lua");
		ScriptEditorView view = ViewOf(await documents.OpenAsync(level));

		Assert.IsInstanceOfType(view.Features?.Definitions, typeof(CatalogDefinitionProvider), "The catalog serves Lua too, so its provider wraps the one of the server.");

		view.Editor.CaretOffset = 12;

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditGoToDefinition));

		Assert.AreEqual("Strings.lua", ActiveFileName(documents), "F12 follows the definition of the server.");

		view = ViewOf(await documents.OpenAsync(level));

		Assert.IsTrue(await view.GoToDefinitionAtAsync(12));
		Assert.AreEqual("Strings.lua", ActiveFileName(documents), "A Ctrl+click follows it too.");

		Assert.AreEqual(0, servers.Sum(static server => server.HoverCalls), "No hover is asked once the server has answered.");
		Assert.IsNull(CatalogTitle(studio), "A definition of the language is never replaced by a catalog entry.");
	});
}
