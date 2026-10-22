using ICSharpCode.AvalonEdit.CodeCompletion;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.CodeActions;
using Nickelony.IDEKit.LanguageFeatures.Completion;
using Nickelony.IDEKit.LanguageFeatures.Diagnostics;
using Nickelony.IDEKit.LanguageFeatures.DocumentSymbols;
using Nickelony.IDEKit.LanguageFeatures.Editing;
using Nickelony.IDEKit.LanguageFeatures.Formatting;
using Nickelony.IDEKit.LanguageFeatures.Hover;
using Nickelony.IDEKit.LanguageFeatures.Navigation;
using Nickelony.IDEKit.LanguageFeatures.Rename;
using Nickelony.IDEKit.LanguageFeatures.SemanticTokens;
using Nickelony.IDEKit.LanguageFeatures.SignatureHelp;
using Nickelony.LanguageServer.Abstractions;
using System.Reflection;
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
				InvokePrivateTask(editor, "RequestCompletionAsync", [typeof(int), typeof(char?)], 3, null).GetAwaiter().GetResult();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);

				CompletionWindow? completionWindow = editor.ActiveCompletionWindow;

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
				InvokePrivateTask(editor, "RequestCompletionAsync", [typeof(int), typeof(char?)], 3, null).GetAwaiter().GetResult();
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
				InvokePrivateTask(editor, "RequestCompletionAsync", [typeof(int), typeof(char?)], 3, null).GetAwaiter().GetResult();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);

				CompletionWindow? firstWindow = editor.ActiveCompletionWindow;
				Assert.IsNotNull(firstWindow);
				ToolTip firstToolTip = GetCompletionToolTip(firstWindow);
				var staleToolTipContent = new TextBlock { Text = "old tooltip" };
				firstToolTip.Content = staleToolTipContent;
				firstToolTip.IsOpen = true;

				editor.Text = "spe";
				editor.CaretOffset = 3;

				InvokePrivateTask(editor, "RequestCompletionAsync", [typeof(int), typeof(char?)], 3, null).GetAwaiter().GetResult();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);

				CompletionWindow? refreshedWindow = editor.ActiveCompletionWindow;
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
				InvokePrivateTask(editor, "RequestCompletionAsync", [typeof(int), typeof(char?)], 3, null).GetAwaiter().GetResult();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);

				InvokePrivateTask(editor, "RequestCompletionAsync", [typeof(int), typeof(char?)], 3, null).GetAwaiter().GetResult();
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

	private static Task InvokePrivateTask(object instance, string methodName, Type[] parameterTypes, params object?[] arguments)
	{
		return (Task)(InvokeInstanceMethod(instance, methodName, parameterTypes, arguments)
			?? throw new InvalidOperationException($"Private instance method '{methodName}' returned null."));
	}

	private static void CloseCompletionWindow(LuaEditor editor)
		=> InvokeInstanceMethod(editor, "CloseCompletionWindow", Type.EmptyTypes);

	private static ToolTip GetCompletionToolTip(CompletionWindow completionWindow)
	{
		FieldInfo field = typeof(CompletionWindow).GetField("toolTip", BindingFlags.Instance | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("CompletionWindow private field 'toolTip' was not found.");

		return (ToolTip)(field.GetValue(completionWindow)
			?? throw new InvalidOperationException("CompletionWindow private field 'toolTip' returned null."));
	}

	private readonly record struct CompletionRequest(string FilePath, string Content, TextPosition Position, string? TriggerCharacter);

	private sealed class FakeLuaCompletionProvider : FakeLanguageServerFeatureProvider
	{
		private readonly Queue<IReadOnlyList<CompletionItem>> _completionResponses = [];

		public List<CompletionRequest> CompletionRequests { get; } = [];

		public void EnqueueCompletionResponse(IReadOnlyList<CompletionItem> items)
			=> _completionResponses.Enqueue(items);

		public override Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(
			Nickelony.IDEKit.LanguageFeatures.Completion.CompletionRequest request,
			CancellationToken cancellationToken = default)
		{
			CompletionRequests.Add(new CompletionRequest(
				request.DocumentId,
				request.DocumentText,
				PositionOf(request.DocumentText, request.CaretOffset),
				request.Context.TriggerCharacter?.ToString()));

			IReadOnlyList<CompletionItem> response = _completionResponses.Count > 0 ? _completionResponses.Dequeue() : [];
			return Task.FromResult(response);
		}
	}
}