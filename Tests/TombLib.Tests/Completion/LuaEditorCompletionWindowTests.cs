using Nickelony.Toolkit.LocalPaths;
using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Completion;
using Nickelony.CodeKit.Text;
using Nickelony.Lsp.Provider.Abstractions;
using TombLib.Scripting.Tests;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TombLib.Scripting.UI.Completion;
using static TombLib.Tests.WPFTestHelper;

namespace TombLib.Tests;

[TestClass]
public class LuaEditorCompletionWindowTests
{
	[TestMethod]
	public void RequestCompletionAsync_OpensCompletionWindowWithCurrentItemsAndOffsets()
	{
		RunInSta(() =>
		{
			var provider = new FakeLuaCompletionProvider();

			provider.EnqueueCompletionResponse(
			[
				new CompletionItem("spawn_room") { Detail = "local variable" }
			]);

			var editor = CreateEditor(provider, "spa");
			Window hostWindow = ShowInHostWindow(editor);

			try
			{
				RequestCompletionAt(editor, 3).GetAwaiter().GetResult();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);

				CompletionPopup? completionWindow = editor.ActiveCompletionWindow;

				Assert.IsNotNull(completionWindow);
				Assert.AreEqual(1, completionWindow.CompletionList.CompletionData.Count);
				Assert.AreEqual(0, completionWindow.StartOffset);
				Assert.AreEqual(3, completionWindow.EndOffset);
				Assert.IsNotNull(completionWindow.CompletionList.ListBox.SelectedItem);
				Assert.AreEqual(1, provider.CompletionRequests.Count);
				Assert.AreEqual(0, provider.CompletionRequests[0].Position.Line);
				Assert.AreEqual(3, provider.CompletionRequests[0].Position.Character);
			}
			finally
			{
				CloseCompletionWindow(editor);
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void RequestCompletionAsync_WhenIntelliSenseIsDisabled_DoesNotQueryProvider()
	{
		RunInSta(() =>
		{
			var provider = new FakeLuaCompletionProvider();
			var editor = CreateEditor(provider, "spa");
			editor.IntelliSenseEnabled = false;
			Window hostWindow = ShowInHostWindow(editor);

			try
			{
				RequestCompletionAt(editor, 3).GetAwaiter().GetResult();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);

				Assert.AreEqual(0, provider.CompletionRequests.Count);
				Assert.IsNull(editor.ActiveCompletionWindow);
			}
			finally
			{
				CloseCompletionWindow(editor);
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void RequestCompletionAsync_RefreshKeepsTheOpenWindowAndReplacesItemsAndTooltip()
	{
		RunInSta(() =>
		{
			var provider = new FakeLuaCompletionProvider();

			provider.EnqueueCompletionResponse(
			[
				new CompletionItem("spawn_room") { Detail = "local variable" }
			]);

			provider.EnqueueCompletionResponse(
			[
				new CompletionItem("spell_room") { Detail = "global variable" }
			]);

			var editor = CreateEditor(provider, "spa");
			Window hostWindow = ShowInHostWindow(editor);

			try
			{
				RequestCompletionAt(editor, 3).GetAwaiter().GetResult();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);

				CompletionPopup? firstWindow = editor.ActiveCompletionWindow;
				Assert.IsNotNull(firstWindow);
				ToolTip firstToolTip = firstWindow.Tooltip;
				var staleToolTipContent = new TextBlock { Text = "old tooltip" };
				firstToolTip.Content = staleToolTipContent;
				firstToolTip.IsOpen = true;

				editor.Text = "spe";
				editor.CaretOffset = 3;

				RequestCompletionAt(editor, 3).GetAwaiter().GetResult();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);

				CompletionPopup? refreshedWindow = editor.ActiveCompletionWindow;
				Assert.IsNotNull(refreshedWindow);
				var refreshedItem = (CompletionData)refreshedWindow.CompletionList.CompletionData[0];

				// The replacement start is unchanged, so the window is refreshed in place rather than recreated;
				// the tooltip of the previous selection must not survive with its stale content.
				Assert.AreSame(firstWindow, refreshedWindow);
				Assert.IsFalse(firstToolTip.IsOpen && ReferenceEquals(staleToolTipContent, firstToolTip.Content));
				Assert.AreEqual("spell_room", refreshedItem.DisplayText);
			}
			finally
			{
				CloseCompletionWindow(editor);
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void RequestCompletionAsync_EmptyResults_CloseExistingWindow()
	{
		RunInSta(() =>
		{
			var provider = new FakeLuaCompletionProvider();

			provider.EnqueueCompletionResponse(
			[
				new CompletionItem("spawn_room") { Detail = "local variable" }
			]);

			provider.EnqueueCompletionResponse([]);

			var editor = CreateEditor(provider, "spa");
			Window hostWindow = ShowInHostWindow(editor);

			try
			{
				RequestCompletionAt(editor, 3).GetAwaiter().GetResult();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);

				RequestCompletionAt(editor, 3).GetAwaiter().GetResult();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);

				Assert.IsNull(editor.ActiveCompletionWindow);
			}
			finally
			{
				CloseCompletionWindow(editor);
				hostWindow.Close();
			}
		});
	}

	private static LuaEditor CreateEditor(ILanguageServerFeatureProvider provider, string text) => new(new Version(1, 0))
	{
		FilePath = @"C:\Workspace\Scripts\test.lua",
		Text = text,
		IntelliSenseProvider = provider
	};

	private static Task RequestCompletionAt(LuaEditor editor, int caretOffset)
	{
		editor.CaretOffset = caretOffset;

		return (Task)(InvokeInstanceMethod(editor, "RequestCompletionAsync", Type.EmptyTypes)
			?? throw new InvalidOperationException("Private instance method 'RequestCompletionAsync' returned null."));
	}

	private static void CloseCompletionWindow(LuaEditor editor)
		=> InvokeInstanceMethod(editor, "CloseCompletionWindow", Type.EmptyTypes);

	private readonly record struct CompletionRequest(string FilePath, string Content, TextPosition Position, string? TriggerCharacter);

	private sealed class FakeLuaCompletionProvider : FakeLanguageServerFeatureProvider
	{
		private readonly Queue<IReadOnlyList<CompletionItem>> _completionResponses = [];

		public List<CompletionRequest> CompletionRequests { get; } = [];

		public void EnqueueCompletionResponse(IReadOnlyList<CompletionItem> items)
			=> _completionResponses.Enqueue(items);

		public override Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(
			Nickelony.CodeKit.LanguageFeatures.Completion.CompletionRequest request,
			CancellationToken cancellationToken = default)
		{
			CompletionRequests.Add(new CompletionRequest(
				request.DocumentUri.LocalPath ?? request.DocumentUri.ToString(),
				request.DocumentText,
				PositionOf(request.DocumentText, request.CaretOffset),
				request.Context.TriggerCharacter?.ToString()));

			IReadOnlyList<CompletionItem> response = _completionResponses.Count > 0 ? _completionResponses.Dequeue() : [];
			return Task.FromResult(response);
		}
	}
}