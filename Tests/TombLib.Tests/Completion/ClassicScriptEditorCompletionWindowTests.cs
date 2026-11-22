using Nickelony.Toolkit.LocalPaths;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Completion;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using System.Windows;
using System.Windows.Threading;
using TombLib.Scripting.ClassicScript.Completion;
using TombLib.Scripting.ClassicScript.Diagnostics;
using TombLib.Scripting.ClassicScript.Hover;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.Navigation;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Signatures;
using TombLib.Scripting.ClassicScript.Syntaxes;
using TombLib.Scripting.UI.ClassicScript;
using TombLib.Scripting.UI.Completion;

namespace TombLib.Tests;

[TestClass]
public class ClassicScriptEditorCompletionWindowTests
{
	private static readonly ICompletionProvider CompletionProvider = CreateCompletionProvider();

	private static ClassicScriptLanguageServices CreateLanguageServices()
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

	private static ICompletionProvider CreateCompletionProvider()
	{
		var lineService = new ClassicScriptLineService();
		var mnemonicCatalogService = new ClassicScriptMnemonicCatalogService();
		var syntaxCatalogService = new ClassicScriptSyntaxCatalogService();
		var commandService = new ClassicScriptCommandService(lineService, mnemonicCatalogService, syntaxCatalogService);

		return new ClassicScriptCompletionProvider(commandService, mnemonicCatalogService);
	}

	[TestMethod]
	public void EmptyLineCompletion_ItemsExposeKindDetailText()
	{
		IReadOnlyList<CompletionItem> completionItems = CompletionProvider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), string.Empty, 0, ClassicScriptCompletionTriggers.EmptyLine)).GetAwaiter().GetResult();

		Assert.AreEqual("Old Command", completionItems.First(item => item.Kind.Identifier == "OldCommand").Detail);
		Assert.AreEqual("New Command", completionItems.First(item => item.Kind.Identifier == "NewCommand").Detail);
		Assert.AreEqual("Section", completionItems.First(item => item.Kind == CompletionItemKind.Section).Detail);
		Assert.AreEqual("Directive", completionItems.First(item => item.Kind == CompletionItemKind.Directive).Detail);
	}

	[TestMethod]
	public void EmptyLineCompletion_CommandItemsComeFromCatalog()
	{
		IReadOnlyList<CompletionItem> completionItems = CompletionProvider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), string.Empty, 0, ClassicScriptCompletionTriggers.EmptyLine)).GetAwaiter().GetResult();

		// FMV is one classic command in the compiler, so it is offered once, as an old command.
		Assert.AreEqual(1, completionItems.Count(item => item.Label.Equals("FMV", StringComparison.Ordinal)));
		Assert.IsTrue(completionItems.Any(item => item.Label.Equals("FMV", StringComparison.Ordinal)
			&& item.Kind.Identifier == "OldCommand"));

		// A classic command without help text is offered too.
		Assert.IsTrue(completionItems.Any(item => item.Label.Equals("Cut", StringComparison.Ordinal)
			&& item.Kind.Identifier == "OldCommand"));

		// Directives are offered with a trailing space and are not duplicated with '='.
		Assert.IsFalse(completionItems.Any(item => item.Label.StartsWith("#DEFINE=", StringComparison.Ordinal)));
		Assert.IsTrue(completionItems.Any(item => item.Kind == CompletionItemKind.Directive
			&& item.Label.StartsWith("#DEFINE ", StringComparison.Ordinal)));
	}

	[TestMethod]
	public void ContextualCompletion_HorizonEquals_OffersEnabledDisabled()
	{
		IReadOnlyList<CompletionItem> completionItems = CompletionProvider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "Horizon= ", 9, ClassicScriptCompletionTriggers.Contextual)).GetAwaiter().GetResult();

		Assert.IsTrue(completionItems.Any(item => item.Label == "ENABLED"));
		Assert.IsTrue(completionItems.Any(item => item.Label == "DISABLED"));
	}

	[TestMethod]
	public void WordCompletion_CaretAtStart_ReturnsNoItems()
	{
		IReadOnlyList<CompletionItem> completionItems = CompletionProvider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "CUST_", 0, ClassicScriptCompletionTriggers.Word)).GetAwaiter().GetResult();

		Assert.AreEqual(0, completionItems.Count);
	}

	[TestMethod]
	public void EmptyLineCompletion_OpensCompletionWindowAtLineOffset()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var languageServices = CreateLanguageServices();
			var editor = new ClassicScriptEditor(new Version(1, 0), languageServices)
			{
				Text = string.Empty
			};

			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				CompletionData[] completionItems = [..
					CompletionProvider.GetCompletionItemsAsync(
						new CompletionRequest(DocumentUri.Untitled("test"), editor.Text, editor.CaretOffset, ClassicScriptCompletionTriggers.EmptyLine)).GetAwaiter().GetResult()
						.Select(item => new CompletionData(item))];
				int lineOffset = editor.Document.GetLineByOffset(editor.CaretOffset).Offset;

				var completionPresenter = (CompletionPresenter)WPFTestHelper.InvokeInstanceMethod(
					editor,
					"get_CompletionPresenter",
					Type.EmptyTypes)
					?? throw new InvalidOperationException("Completion presenter was not found.");

				bool opened = completionPresenter.OpenOrRefresh(completionItems, TextRange.FromBounds(lineOffset, editor.CaretOffset));

				WPFTestHelper.PumpDispatcher(editor.Dispatcher, DispatcherPriority.Background);

				CompletionPopup? completionWindow = editor.ActiveCompletionWindow;

				Assert.IsTrue(opened);
				Assert.IsNotNull(completionWindow);
				Assert.IsTrue(completionWindow.CompletionList.CompletionData.Count > 0);
				Assert.AreEqual(0, completionWindow.StartOffset);
			}
			finally
			{
				editor.ActiveCompletionWindow?.Close();
				hostWindow.Close();
			}
		});
	}
}
