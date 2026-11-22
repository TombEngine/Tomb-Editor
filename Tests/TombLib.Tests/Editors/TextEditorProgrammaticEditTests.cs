using Nickelony.CodeKit.Documents.Replacement;
using Nickelony.CodeKit.Editor.Wpf.Text;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Threading;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Diagnostics;
using TombLib.Scripting.ClassicScript.Hover;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.Navigation;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Signatures;
using TombLib.Scripting.ClassicScript.Syntaxes;
using TombLib.Scripting.ClassicScript.Writers;
using TombLib.Scripting.TRX;
using TombLib.Scripting.TRX.Completion;
using TombLib.Scripting.TRX.Hover;
using TombLib.Scripting.TRX.Navigation;
using TombLib.Scripting.TRX.Services;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.ClassicScript;
using TombLib.Scripting.UI.Editing;
using TombLib.Scripting.UI.Editors;

namespace TombLib.Tests;

[TestClass]
public class TextEditorProgrammaticEditTests
{
	private static ClassicScriptLanguageServices CreateClassicScriptLanguageServices()
	{
		var lineService = new ClassicScriptLineService();
		var mnemonicCatalogService = new ClassicScriptMnemonicCatalogService();
		var syntaxCatalogService = new ClassicScriptSyntaxCatalogService();
		var commandService = new ClassicScriptCommandService(lineService, mnemonicCatalogService, syntaxCatalogService);
		var indexService = new ClassicScriptIndexService(commandService, lineService, mnemonicCatalogService);
		var diagnosticsProvider = new ClassicScriptDiagnosticsProvider(lineService, commandService, syntaxCatalogService);

		return new ClassicScriptLanguageServices(
			new ClassicScriptDefinitionProvider(commandService),
			new ClassicScriptHoverProvider(lineService, commandService, mnemonicCatalogService),
			new ClassicScriptSignatureHelpProvider(commandService),
			diagnosticsProvider,
			lineService,
			commandService,
			indexService);
	}

	private static TRXLanguageServices CreateTrxLanguageServices()
	{
		var lineService = new TRXLineService();
		var documentService = new TRXDocumentService(lineService);
		var schemaService = new TRXGameFlowSchemaService(TRXResourcePaths.GetGameFlowSchemaPath());

		return new TRXLanguageServices(
			schemaService,
			lineService,
			documentService,
			new TRXDefinitionProvider(documentService),
			new TRXGameFlowCompletionService(schemaService),
			new TRXGameFlowHoverService(schemaService));
	}

	[TestMethod]
	public void InputFreeIndex_InsertsNextFreeIndexAtCaret()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new ClassicScriptEditor(new Version(1, 0), CreateClassicScriptLanguageServices())
			{
				Text = "[Triggers]\r\nTriggerGroup= \r\n"
			};
			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				editor.CaretOffset = 26;
				editor.InputFreeIndex();

				Assert.AreEqual("[Triggers]\r\nTriggerGroup= 1\r\n", editor.Text);
				Assert.AreEqual(27, editor.CaretOffset);
			}
			finally
			{
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void InputFreeIndex_DoesNotOpenCompletionWindow()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new ClassicScriptEditor(new Version(1, 0), CreateClassicScriptLanguageServices())
			{
				Text = "[Triggers]\r\nTriggerGroup= \r\n"
			};
			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				editor.CaretOffset = 26;
				editor.InputFreeIndex();
				WPFTestHelper.PumpDispatcher(editor.Dispatcher, DispatcherPriority.Background);

				Assert.IsNull(editor.ActiveCompletionWindow);
			}
			finally
			{
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void PluginEntryEdit_AppliedThroughTheWorkspaceApplier_IsASingleUndoStep()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new ClassicScriptEditor(new Version(1, 0), CreateClassicScriptLanguageServices())
			{
				Text = "[Options]\r\nPlugin= 0, SomePlugin, IGNORE"
			};
			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				editor.Document.UndoStack.ClearAll();

				bool applied = ApplyPluginEntry(editor, "NewPlugin");

				Assert.IsTrue(applied);
				Assert.AreEqual("[Options]\r\nPlugin= 0, SomePlugin, IGNORE\r\nPlugin= 1, NewPlugin, IGNORE", editor.Text);
				Assert.IsTrue(editor.Document.UndoStack.CanUndo);

				editor.Document.UndoStack.Undo();

				Assert.AreEqual("[Options]\r\nPlugin= 0, SomePlugin, IGNORE", editor.Text);
				Assert.IsFalse(editor.Document.UndoStack.CanUndo);
			}
			finally
			{
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void PluginEntryEdit_AppliedThroughTheWorkspaceApplier_MarksContentChanged()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new ClassicScriptEditor(new Version(1, 0), CreateClassicScriptLanguageServices())
			{
				Text = "[Options]\r\nPlugin= 0, SomePlugin, IGNORE"
			};
			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				editor.ApplyPersistedContent(editor.Text);
				Assert.IsFalse(editor.IsContentChanged);

				bool applied = ApplyPluginEntry(editor, "NewPlugin");

				Assert.IsTrue(applied);
				Assert.IsTrue(editor.IsContentChanged);
			}
			finally
			{
				hostWindow.Close();
			}
		});
	}

	private static bool ApplyPluginEntry(ClassicScriptEditor editor, string pluginString)
	{
		ClassicScriptLanguageServices services = CreateClassicScriptLanguageServices();
		var writer = new ClassicScriptScriptWriter(services.CommandService, services.IndexService, services.LineService);
		WorkspaceEdit? edit = writer.AddPluginEntry(DocumentUri.FromLocalPath(@"C:\Project\Script\Script.txt"), new TextDocumentSnapshot(editor.Document), pluginString);

		return edit is not null && new TextWorkspaceEditApplier(new SingleEditorHost(editor)).Apply(edit).Outcome == DocumentReplacementOutcome.Completed;
	}

	private sealed class SingleEditorHost : ITextEditorHost
	{
		private readonly TextEditorBase _editor;

		public SingleEditorHost(TextEditorBase editor)
			=> _editor = editor;

		public TextEditorBase OpenTextEditor(string filePath, EditorType editorType = EditorType.Default, bool openSourceView = false)
			=> _editor;

		public IReadOnlyList<IEditorControl> GetOpenEditors(string filePath)
			=> [_editor];

		public TResult ExecutePreservingSelection<TResult>(Func<TResult> action)
			=> action();
	}

	[TestMethod]
	public void TrxBracketAutospacing_EnterInsideBraces_ExpandsBrackets()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new TRXEditor(new Version(1, 0), CreateTrxLanguageServices())
			{
				Text = "{}"
			};
			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				editor.CaretOffset = 1;
				editor.TextArea.PerformTextInput("\n");

				Assert.AreEqual("{\r\n\r\n\t}", editor.Text);
				Assert.AreEqual(6, editor.CaretOffset);
			}
			finally
			{
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void TrxBracketAutospacing_HelperInsertIsSingleUndoStep()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new TRXEditor(new Version(1, 0), CreateTrxLanguageServices())
			{
				Text = "{}"
			};
			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				editor.CaretOffset = 1;
				editor.Document.UndoStack.ClearAll();

				editor.TextArea.PerformTextInput("\n");

				Assert.AreEqual("{\r\n\r\n\t}", editor.Text);

				// The user's newline is one undo step; the helper's newline-plus-tab is one grouped step.
				editor.Document.UndoStack.Undo();
				Assert.AreEqual("{\r\n}", editor.Text);

				editor.Document.UndoStack.Undo();
				Assert.AreEqual("{}", editor.Text);
				Assert.IsFalse(editor.Document.UndoStack.CanUndo);
			}
			finally
			{
				hostWindow.Close();
			}
		});
	}
}
