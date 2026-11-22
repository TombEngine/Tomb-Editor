using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Completion;
using System.Windows;
using System.Windows.Threading;
using TombLib.Scripting.GameFlowScript.Completion;
using TombLib.Scripting.GameFlowScript.Hover;
using TombLib.Scripting.GameFlowScript.Navigation;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.UI.Completion;
using TombLib.Scripting.UI.GameFlowScript;

namespace TombLib.Tests;

[TestClass]
public class GameFlowEditorCompletionWindowTests
{
	private static GameFlowLanguageServices CreateLanguageServices()
	{
		var lineService = new GameFlowScriptLineService();
		var documentService = new GameFlowScriptDocumentService(lineService);

		return new GameFlowLanguageServices(
			new GameFlowDefinitionProvider(documentService),
			new GameFlowHoverProvider(),
			new GameFlowCompletionProvider(),
			lineService,
			documentService);
	}

	[TestMethod]
	public void CompletionWindow_ClosingItClearsTheActiveWindow()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new GameFlowEditor(new Version(1, 0), CreateLanguageServices())
			{
				Text = "test"
			};

			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				CompletionPresenter completionPresenter = GetCompletionPresenter(editor);

				Assert.IsTrue(completionPresenter.OpenOrRefresh([new CompletionData("Level")], TextRange.FromBounds(1, 3)));
				WPFTestHelper.PumpDispatcher(editor.Dispatcher, DispatcherPriority.Background);

				CompletionPopup? completionWindow = editor.ActiveCompletionWindow;
				Assert.IsNotNull(completionWindow);

				completionWindow.Close();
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
	public void OpenOrRefreshCompletionWindow_WithChangedRange_ReplacesTheVisibleWindow()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new GameFlowEditor(new Version(1, 0), CreateLanguageServices())
			{
				Text = "test"
			};

			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				CompletionPresenter completionPresenter = GetCompletionPresenter(editor);

				Assert.IsTrue(completionPresenter.OpenOrRefresh([new CompletionData("Level")], TextRange.FromBounds(1, 3)));
				WPFTestHelper.PumpDispatcher(editor.Dispatcher, DispatcherPriority.Background);

				CompletionPopup? firstWindow = editor.ActiveCompletionWindow;
				Assert.IsNotNull(firstWindow);

				// A changed replacement start closes the visible window and opens a new one instead of
				// leaving the old window open.
				Assert.IsTrue(completionPresenter.OpenOrRefresh([new CompletionData("Level")], TextRange.FromBounds(0, 2)));
				WPFTestHelper.PumpDispatcher(editor.Dispatcher, DispatcherPriority.Background);

				CompletionPopup? secondWindow = editor.ActiveCompletionWindow;

				Assert.AreNotSame(firstWindow, secondWindow);
				Assert.IsFalse(firstWindow.IsOpen);
				Assert.IsTrue(secondWindow!.IsOpen);
			}
			finally
			{
				editor.ActiveCompletionWindow?.Close();
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void OpenOrRefreshCompletionWindow_PopulatesItemsAndOffsets()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new GameFlowEditor(new Version(1, 0), CreateLanguageServices())
			{
				Text = "test"
			};

			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				CompletionPresenter completionPresenter = GetCompletionPresenter(editor);

				bool opened = completionPresenter.OpenOrRefresh([new CompletionData("Level")], TextRange.FromBounds(1, 3));

				WPFTestHelper.PumpDispatcher(editor.Dispatcher, DispatcherPriority.Background);

				CompletionPopup? completionWindow = editor.ActiveCompletionWindow;

				Assert.IsTrue(opened);
				Assert.IsNotNull(completionWindow);
				Assert.AreEqual(1, completionWindow.CompletionList.CompletionData.Count);
				Assert.AreEqual(1, completionWindow.StartOffset);
				Assert.AreEqual(3, completionWindow.EndOffset);
			}
			finally
			{
				editor.ActiveCompletionWindow?.Close();
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void RequestOpenCompletion_OpensTheWindowThroughTheEditorsRequestGate()
	{
		WPFTestHelper.RunInSta(() =>
		{
			var editor = new GameFlowEditor(new Version(1, 0), CreateLanguageServices())
			{
				Text = "T"
			};

			editor.CaretOffset = 1;

			Window hostWindow = WPFTestHelper.ShowInHostWindow(editor);

			try
			{
				var request = (Task<bool>)(WPFTestHelper.InvokeInstanceMethod(editor, "RequestOpenCompletionAsync", Type.EmptyTypes)
					?? throw new InvalidOperationException("RequestOpenCompletionAsync returned null."));

				bool opened = request.GetAwaiter().GetResult();
				WPFTestHelper.PumpDispatcher(editor.Dispatcher, DispatcherPriority.Background);

				Assert.IsTrue(opened);
				Assert.IsNotNull(editor.ActiveCompletionWindow);
			}
			finally
			{
				editor.ActiveCompletionWindow?.Close();
				hostWindow.Close();
			}
		});
	}

	private static CompletionPresenter GetCompletionPresenter(GameFlowEditor editor)
	{
		object? presenter = WPFTestHelper.InvokeInstanceMethod(editor, "get_CompletionPresenter", Type.EmptyTypes);

		return presenter as CompletionPresenter
			?? throw new InvalidOperationException("Completion presenter was not found.");
	}
}
