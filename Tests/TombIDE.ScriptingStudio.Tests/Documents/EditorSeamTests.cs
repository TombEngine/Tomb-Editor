using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Tests.Languages;
using TombIDE.ScriptingStudio.Workbench.Session;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The seam for editors that are no text editor (phase 5 review #5): which editor opens a file, and that such a tab is listed, closed and restored with
/// its kind like any other.
/// </summary>
[TestClass]
public class EditorSeamTests
{
	private const string TableEditorId = "fake.table";

	private static readonly CustomEditorContribution s_table = new(TableEditorId, "Fake.Table", ["*.table"], ContentCheck: null, IsDefault: true);

	private static void Serve(IServiceCollection services, FakeFactory factory)
	{
		var module = new FakeLanguageModule("classicScript", customEditors: [s_table]);
		ScriptEngineProfile profile = TestProfiles.ClassicScriptAndLua with
		{
			Languages = [new LanguageBinding(new("classicScript"), ".", ["**/*.txt", "**/*.table"], [])]
		};

		LanguageModuleTests.ServeModules(services, profile, new WithEditors(module, factory));
	}

	[TestMethod]
	public void AFileWithADefaultCustomEditor_OpensInIt_AndATextFileStaysInTheTextEditor() => WpfTestHost.RunAsync(async () =>
	{
		var factory = new FakeFactory();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => Serve(services, factory));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string table = Path.Combine(studio.ScriptFolder, "Data.table");

		File.WriteAllText(table, "rows\r\n");

		EditorTab tab = (await documents.OpenAsync(table))!;
		IStudioEditor editor = DocumentSession.EditorOf(tab)!;

		Assert.AreEqual(TableEditorId, editor.EditorId);
		Assert.IsNull(DocumentSession.ViewOf(tab), "A custom editor is no text editor: the Edit commands see no view.");
		Assert.AreSame(editor.Element, DocumentSession.ContentOf(tab));

		string notes = Path.Combine(studio.ScriptFolder, "Notes.txt");

		File.WriteAllText(notes, "x\r\n");

		Assert.AreEqual(TextStudioEditor.Id, DocumentSession.EditorOf(await documents.OpenAsync(notes))!.EditorId);
		Assert.AreEqual(1, factory.Created);
	});

	[TestMethod]
	public void AFactoryThatCannotShowTheFile_LeavesItToTheTextEditor() => WpfTestHost.RunAsync(async () =>
	{
		var factory = new FakeFactory { Refuse = true };

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => Serve(services, factory));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string table = Path.Combine(studio.ScriptFolder, "Data.table");

		File.WriteAllText(table, "rows\r\n");

		Assert.AreEqual(TextStudioEditor.Id, DocumentSession.EditorOf(await documents.OpenAsync(table))!.EditorId);
	});

	[TestMethod]
	public void TheTabOfACustomEditor_IsSavedWithItsKind_AndComesBackAsTheSameEditor() => WpfTestHost.RunAsync(async () =>
	{
		var factory = new FakeFactory();
		string root;

		await using (StudioHarness first = await StudioHarness.StartAsync(configure: services => Serve(services, factory)))
		{
			var documents = first.Services.GetRequiredService<DocumentSession>();
			string table = Path.Combine(first.ScriptFolder, "Data.table");

			File.WriteAllText(table, "rows\r\n");
			_ = await documents.OpenAsync(table);

			root = await first.StopAsync();
		}

		string tabsFile = Path.Combine(root, ".tide", "state", TabsState.FileName);
		using JsonDocument saved = JsonDocument.Parse(File.ReadAllText(tabsFile));
		JsonElement tabs = Property(saved.RootElement, "tabs");

		Assert.IsTrue(tabs.EnumerateArray().Any(static tab => Property(tab, "editorId").GetString() == TableEditorId), "The tab of the custom editor is in tabs.json with its kind.");

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root, configure: services => Serve(services, factory));

		var restored = second.Services.GetRequiredService<DocumentSession>();

		Assert.IsTrue(restored.Layout.Groups.SelectMany(static group => group.Tabs).Any(static tab => DocumentSession.EditorOf(tab)?.EditorId == TableEditorId), "The restored tab opens in the custom editor.");
		Assert.AreEqual(2, factory.Created);
	});

	[TestMethod]
	public void AClosedCustomEditor_IsDisposedWithItsTab() => WpfTestHost.RunAsync(async () =>
	{
		var factory = new FakeFactory();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => Serve(services, factory));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string table = Path.Combine(studio.ScriptFolder, "Data.table");

		File.WriteAllText(table, "rows\r\n");

		EditorTab tab = (await documents.OpenAsync(table))!;

		_ = await documents.Closer.CloseAsync(tab);

		Assert.IsTrue(factory.Editors.Single().IsDisposed);
	});

	// The state file writes camel case; the test does not care which.
	private static JsonElement Property(JsonElement element, string name)
		=> element.EnumerateObject().First(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)).Value;

	private sealed class WithEditors(FakeLanguageModule inner, FakeFactory factory) : IStudioLanguageModule
	{
		public ScriptLanguageId LanguageId => inner.LanguageId;

		public IScriptLanguage Language => inner.Language;

		public IDisposable Register(StudioModuleContext context)
		{
			var list = new DisposableList();

			_ = list.Add(inner.Register(context));
			_ = list.Add(context.Editors.Register(factory));

			return list;
		}

		public IDisposable Activate(ActiveBinding binding)
			=> inner.Activate(binding);
	}

	private sealed class FakeFactory : IStudioEditorFactory
	{
		public string EditorId => TableEditorId;

		public bool Refuse { get; init; }

		public int Created { get; private set; }

		public List<FakeEditor> Editors { get; } = [];

		public Task<IStudioEditor?> CreateAsync(EditorCreationContext context, CancellationToken cancellationToken)
		{
			if (Refuse)
				return Task.FromResult<IStudioEditor?>(null);

			Created++;

			var editor = new FakeEditor(context.Snapshot.DocumentUri);

			Editors.Add(editor);

			return Task.FromResult<IStudioEditor?>(editor);
		}
	}

	private sealed class FakeEditor(DocumentUri documentUri) : IStudioEditor
	{
		public string EditorId => TableEditorId;

		public UIElement Element { get; } = new TextBlock { Text = "table" };

		public DocumentUri? DocumentUri => documentUri;

		public ScriptEditorView? TextView => null;

		public bool HasPendingEdits => false;

		public bool IsDisposed { get; private set; }

		public void Dispose()
			=> IsDisposed = true;
	}
}
