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
using Nickelony.CodeKit.Text;
using Nickelony.Lsp.Provider.Abstractions;
using TombLib.Scripting.Tests;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using static TombLib.Tests.WPFTestHelper;

namespace TombLib.Tests;

[TestClass]
public class LuaEditorRequestCancellationTests
{
	[TestMethod]
	public void CompletionRequest_ObservesCancellation_WhenRequestsAreInvalidated()
	{
		RunInSta(() =>
		{
			var provider = new TrackingIntelliSenseProvider();
			var editor = CreateEditor(provider, "spa");
			Window hostWindow = ShowInHostWindow(editor);

			try
			{
				_ = InvokeCompletionRequest(editor);

				Assert.IsFalse(provider.LastCompletionToken.IsCancellationRequested);

				InvokeInstanceMethod(editor, "InvalidateAsyncEditorRequests", Type.EmptyTypes);

				Assert.IsTrue(provider.LastCompletionToken.IsCancellationRequested);

				provider.CompleteCompletionRequest();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);
			}
			finally
			{
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void SignatureHelpRequest_ObservesCancellation_WhenRequestsAreInvalidated()
	{
		RunInSta(() =>
		{
			var provider = new TrackingIntelliSenseProvider();
			var editor = CreateEditor(provider, "spawn(");
			Window hostWindow = ShowInHostWindow(editor);

			try
			{
				_ = InvokeSignatureHelpRequest(editor);

				Assert.IsFalse(provider.LastSignatureHelpToken.IsCancellationRequested);

				InvokeInstanceMethod(editor, "InvalidateAsyncEditorRequests", Type.EmptyTypes);

				Assert.IsTrue(provider.LastSignatureHelpToken.IsCancellationRequested);

				provider.CompleteSignatureHelpRequest();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);
			}
			finally
			{
				hostWindow.Close();
			}
		});
	}

	[TestMethod]
	public void Load_ObservesCancellation_WhenEditorRequestsArePending()
	{
		RunInSta(() =>
		{
			string filePath = Path.Combine(Path.GetTempPath(), $"tomb-editor-{Guid.NewGuid():N}.lua");
			File.WriteAllText(filePath, "local loaded = true");

			var provider = new TrackingIntelliSenseProvider();
			var editor = CreateEditor(provider, "spa");
			Window hostWindow = ShowInHostWindow(editor);

			try
			{
				_ = InvokeCompletionRequest(editor);
				Assert.IsFalse(provider.LastCompletionToken.IsCancellationRequested);

				editor.Load(filePath, default);

				Assert.IsTrue(provider.LastCompletionToken.IsCancellationRequested);
			}
			finally
			{
				hostWindow.Close();
				File.Delete(filePath);
			}
		});
	}

	[TestMethod]
	public void CompletionRequest_ObservesCancellation_WhenEditorIsDisposed()
	{
		RunInSta(() =>
		{
			var provider = new TrackingIntelliSenseProvider();
			var editor = CreateEditor(provider, "spa");
			Window hostWindow = ShowInHostWindow(editor);

			try
			{
				_ = InvokeCompletionRequest(editor);

				Assert.IsFalse(provider.LastCompletionToken.IsCancellationRequested);

				editor.Dispose();

				Assert.IsTrue(provider.LastCompletionToken.IsCancellationRequested);

				provider.CompleteCompletionRequest();
				PumpDispatcher(editor.Dispatcher, DispatcherPriority.ContextIdle);
			}
			finally
			{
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

	private static Task InvokeCompletionRequest(LuaEditor editor)
	{
		editor.CaretOffset = 3;

		return (Task)(InvokeInstanceMethod(editor, "RequestCompletionAsync", Type.EmptyTypes)
			?? throw new InvalidOperationException("RequestCompletionAsync returned null."));
	}

	private static Task InvokeSignatureHelpRequest(LuaEditor editor)
	{
		return (Task)(InvokeInstanceMethod(editor, "RequestSignatureHelpAsync", [typeof(int)], 6)
			?? throw new InvalidOperationException("RequestSignatureHelpAsync returned null."));
	}

	private sealed class TrackingIntelliSenseProvider : FakeLanguageServerFeatureProvider
	{
		private readonly TaskCompletionSource<IReadOnlyList<CompletionItem>> _completionResponse = new();
		private readonly TaskCompletionSource<SignatureHelpInformation?> _signatureHelpResponse = new();

		public CancellationToken LastCompletionToken { get; private set; }

		public CancellationToken LastSignatureHelpToken { get; private set; }

		public override Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
		{
			LastCompletionToken = cancellationToken;
			return _completionResponse.Task;
		}

		public override Task<SignatureHelpInformation?> GetSignatureHelpAsync(SignatureHelpRequest request, CancellationToken cancellationToken = default)
		{
			LastSignatureHelpToken = cancellationToken;
			return _signatureHelpResponse.Task;
		}

		public void CompleteCompletionRequest()
			=> _completionResponse.TrySetResult([]);

		public void CompleteSignatureHelpRequest()
			=> _signatureHelpResponse.TrySetResult(null);
	}
}