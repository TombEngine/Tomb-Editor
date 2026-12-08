using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.Commands;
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
[TestClass]
public class IrisScriptDefinitionTests
{
	private const string Script =
		"[Language]\r\nFile= 0,English.txt\r\n\r\n"
		+ "#INCLUDE \"levels.txt\"\r\n"
		+ "#DEFINE MY_FLAG 5\r\n\r\n"
		+ "[Options]\r\nDefaultWindowsFont= ENABLED\r\n\r\n"
		+ "[Level]\r\nName= First Level\r\nSnow= MY_FLAG\r\n";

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

	private static Task<StudioHarness> StartAsync(string script = Script)
		=> StudioHarness.StartAsync(
			seed: studio =>
			{
				_ = Directory.CreateDirectory(Path.Combine(studio.Root, "Engine"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), script);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "levels.txt"), "[Level]\r\nName= Second Level\r\n");
			},
			configure: services =>
			{
				services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua));
				services.AddSingleton<ITextClipboard>(new SilentClipboard());
				services.AddSingleton<IReferenceDescriptionRenderer>(new TextBlockRenderer());
			});

	private static int OffsetOf(ScriptEditorView view, string word, string after = "")
		=> view.Editor.Text.IndexOf(word, after.Length == 0 ? 0 : view.Editor.Text.IndexOf(after, StringComparison.Ordinal), StringComparison.Ordinal);

	private static string? CatalogTitle(StudioHarness studio)
		=> studio.Services.GetRequiredService<ReferenceGroupService>().ReferenceGroup is { Tabs.Count: > 0 } group ? ((ReferenceTabContent)group.Tabs[0].Tag!).Title.TrimEnd('=', ' ') : null;

	[TestMethod]
	public void F12OnADefineUsage_GoesToTheDefineLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView view = documents.ActiveView!;

		view.Editor.CaretOffset = OffsetOf(view, "MY_FLAG", "Snow=") + 3;

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditGoToDefinition));

		Assert.AreEqual(5, view.Editor.TextArea.Caret.Line, "The caret is on the #DEFINE line.");
		Assert.IsNull(CatalogTitle(studio), "A definition in the project shows no catalog entry.");
	});

	[TestMethod]
	public void CtrlClickOnADefineUsage_GoesToTheDefineLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = documents.ActiveView!;

		Assert.IsTrue(await PointerGesture.CtrlClickAsync(view, OffsetOf(view, "MY_FLAG", "Snow=") + 3));
		Assert.AreEqual(5, view.Editor.TextArea.Caret.Line, "The caret is on the #DEFINE line.");
		Assert.IsNull(CatalogTitle(studio));
	});

	[TestMethod]
	public void F12OnAnIncludedFile_OpensIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView view = documents.ActiveView!;

		view.Editor.CaretOffset = OffsetOf(view, "levels.txt") + 3;

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditGoToDefinition));

		Assert.AreEqual("levels.txt", Path.GetFileName(documents.ActiveView!.DocumentUri!.LocalPath));
	});

	[TestMethod]
	public void F12OnABuiltInCommand_OpensItsCatalogEntryBesideTheCode() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView view = documents.ActiveView!;

		view.Editor.CaretOffset = OffsetOf(view, "DefaultWindowsFont") + 4;

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditGoToDefinition));

		Assert.AreEqual("DefaultWindowsFont", CatalogTitle(studio));
		Assert.AreEqual("Script.txt", Path.GetFileName(documents.ActiveView!.DocumentUri!.LocalPath), "The code stays where it was.");
	});

	[TestMethod]
	public void CtrlClickOnABuiltInCommand_OpensItsCatalogEntryBesideTheCode() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = documents.ActiveView!;

		Assert.IsTrue(await PointerGesture.CtrlClickAsync(view, OffsetOf(view, "DefaultWindowsFont") + 4));
		Assert.AreEqual("DefaultWindowsFont", CatalogTitle(studio));
	});

	[TestMethod]
	public void CtrlClickOnAWordThatNothingDefines_ShowsNothingAndRaisesNoDialog() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = documents.ActiveView!;

		_ = await PointerGesture.CtrlClickAsync(view, OffsetOf(view, "First Level") + 2);

		Assert.IsNull(CatalogTitle(studio));
		Assert.AreEqual("Script.txt", Path.GetFileName(documents.ActiveView!.DocumentUri!.LocalPath));
	});

	[TestMethod]
	public void LuaKeepsItsOwnDefinitions_ForF12AndForACtrlClick() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Strings.lua"), "function OnStart() end\r\nOnStart()\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Level.lua"), "local x = OnStart\r\n");
			},
			configure: services => services.AddSingleton(new LuaServerOverride(binding => new DefinitionServer(binding.BindingRoot))),
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "NotThere.lua",
			hasLanguageFile: false);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		string level = Path.Combine(studio.ScriptFolder, "Level.lua");
		ScriptEditorView view = DocumentSession.GetView(await documents.OpenAsync(level))!;

		view.Editor.CaretOffset = 12;

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditGoToDefinition));

		Assert.AreEqual("Strings.lua", Path.GetFileName(documents.ActiveView!.DocumentUri!.LocalPath), "F12 follows the definition of the server.");

		view = DocumentSession.GetView(await documents.OpenAsync(level))!;

		Assert.IsTrue(await PointerGesture.CtrlClickAsync(view, 12));
		Assert.AreEqual("Strings.lua", Path.GetFileName(documents.ActiveView!.DocumentUri!.LocalPath), "A Ctrl+click follows it too.");
		Assert.IsNull(CatalogTitle(studio), "A definition of the language is never replaced by a catalog entry.");
	});

	private sealed class DefinitionServer(string root) : FakeLanguageServerFeatureProvider
	{
		public string Root { get; } = root;

		public override Task<DefinitionLocation?> GetDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
		{
			string folder = Path.GetDirectoryName(request.DocumentUri.LocalPath)!;

			return Task.FromResult<DefinitionLocation?>(
				new DefinitionLocation(new TextPositionRange(new TextPosition(0, 9), new TextPosition(0, 16)), DocumentUri.FromLocalPath(Path.Combine(folder, "Strings.lua"))));
		}

		public override void Dispose()
		{ }

		public override ValueTask DisposeAsync()
			=> ValueTask.CompletedTask;
	}
}
