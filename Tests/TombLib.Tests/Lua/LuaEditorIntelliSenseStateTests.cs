using Nickelony.Toolkit.LocalPaths;
using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Completion;
using Nickelony.CodeKit.LanguageFeatures.Controllers.SignatureHelp;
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
using Nickelony.Lsp.Protocol;
using Nickelony.Lsp.Provider.Abstractions;
using TombLib.Scripting.Tests;
using System.Reflection;
using System.Windows;
using static TombLib.Tests.WPFTestHelper;

namespace TombLib.Tests;

[TestClass]
public class LuaEditorIntelliSenseStateTests
{
	[TestMethod]
	public void ShouldRefreshSignatureHelpAfterTextInput_ReturnsTrueWhenSignatureHelpPresentationIsVisibleOrRequestPending()
	{
		bool shouldRefresh = InvokePrivateStaticBooleanMethod(
			"ShouldRefreshSignatureHelpAfterTextInput",
			[typeof(string), typeof(bool)],
			"a",
			true);

		Assert.IsTrue(shouldRefresh);
	}

	[TestMethod]
	public void ShouldRefreshSignatureHelpAfterTextInput_ReturnsFalseWhenSignatureHelpIsInactive()
	{
		bool shouldRefresh = InvokePrivateStaticBooleanMethod(
			"ShouldRefreshSignatureHelpAfterTextInput",
			[typeof(string), typeof(bool)],
			"a",
			false);

		Assert.IsFalse(shouldRefresh);
	}

	[TestMethod]
	public void ShouldDismissSignatureHelpOnAutoClosingSkip_ReturnsTrueOnlyForMatchingParenthesis()
	{
		bool shouldDismissMatchingParenthesis = InvokePrivateStaticBooleanMethod(
			"ShouldDismissSignatureHelpOnAutoClosingSkip",
			[typeof(string), typeof(string)],
			")",
			")");

		bool shouldDismissOtherElement = InvokePrivateStaticBooleanMethod(
			"ShouldDismissSignatureHelpOnAutoClosingSkip",
			[typeof(string), typeof(string)],
			"]",
			")");

		Assert.IsTrue(shouldDismissMatchingParenthesis);
		Assert.IsFalse(shouldDismissOtherElement);
	}

	[TestMethod]
	public void GetCompletionScope_AnswersCodeWhereTypingMayOpenCompletion()
	{
		RunInSta(() =>
		{
			var editor = new LuaEditor(new Version(1, 0))
			{
				FilePath = @"C:\Workspace\Scripts\test.lua",
				Text = "string.\nlocal value = str\n-- note",
				IntelliSenseProvider = new FakeLuaIntellisenseProvider()
			};

			Assert.AreEqual(CompletionScopes.Code, GetCompletionScope(editor, 7));
			Assert.AreEqual(CompletionScopes.Code, GetCompletionScope(editor, 25));
			Assert.AreEqual(CompletionScopes.None, GetCompletionScope(editor, 31));
		});
	}

	[TestMethod]
	public void GetCompletionScope_AnswersNoneAfterAMemberAccessWordAndWhileCompletionIsOff()
	{
		RunInSta(() =>
		{
			var editor = new LuaEditor(new Version(1, 0))
			{
				FilePath = @"C:\Workspace\Scripts\test.lua",
				Text = "string.r",
				IntelliSenseProvider = new FakeLuaIntellisenseProvider()
			};

			Assert.AreEqual(CompletionScopes.None, GetCompletionScope(editor, 8));

			editor.Text = "str";
			Assert.AreEqual(CompletionScopes.Code, GetCompletionScope(editor, 3));

			editor.CompletionEnabled = false;
			Assert.AreEqual(CompletionScopes.None, GetCompletionScope(editor, 3));
		});
	}

	[TestMethod]
	public void ShouldKeepCompletionWindowOpen_ReturnsTrueOnlyForIdentifierCharacters()
	{
		Assert.IsTrue(InvokePrivateStaticBooleanMethod(
			"ShouldKeepCompletionWindowOpen",
			[typeof(string)],
			"a"));

		Assert.IsTrue(InvokePrivateStaticBooleanMethod(
			"ShouldKeepCompletionWindowOpen",
			[typeof(string)],
			"_"));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"ShouldKeepCompletionWindowOpen",
			[typeof(string)],
			[null]));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"ShouldKeepCompletionWindowOpen",
			[typeof(string)],
			"."));
	}

	[TestMethod]
	public void IsAsyncEditorResultCurrent_ReturnsTrueForCurrentLoadedAvailableRequest()
	{
		bool isCurrent = InvokePrivateStaticBooleanMethod(
			"IsAsyncEditorResultCurrent",
			[typeof(bool), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(bool)],
			false,
			3,
			3,
			8,
			8,
			2,
			2,
			true,
			true);

		Assert.IsTrue(isCurrent);
	}

	[TestMethod]
	public void IsAsyncEditorResultCurrent_RejectsCanceledOrStaleResults()
	{
		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"IsAsyncEditorResultCurrent",
			[typeof(bool), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(bool)],
			true,
			3,
			3,
			8,
			8,
			2,
			2,
			true,
			true));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"IsAsyncEditorResultCurrent",
			[typeof(bool), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(bool)],
			false,
			3,
			4,
			8,
			8,
			2,
			2,
			true,
			true));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"IsAsyncEditorResultCurrent",
			[typeof(bool), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(bool)],
			false,
			3,
			3,
			8,
			9,
			2,
			2,
			true,
			true));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"IsAsyncEditorResultCurrent",
			[typeof(bool), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(bool)],
			false,
			3,
			3,
			8,
			8,
			2,
			3,
			true,
			true));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"IsAsyncEditorResultCurrent",
			[typeof(bool), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(bool)],
			false,
			3,
			3,
			8,
			8,
			2,
			2,
			false,
			true));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"IsAsyncEditorResultCurrent",
			[typeof(bool), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(bool)],
			false,
			3,
			3,
			8,
			8,
			2,
			2,
			true,
			false));
	}

	[TestMethod]
	public void IsCompletionItemCurrent_ReturnsTrueForMatchingMetadata()
	{
		bool isCurrent = InvokePrivateStaticBooleanMethod(
			"IsCompletionItemCurrent",
			[typeof(long?), typeof(int), typeof(int?), typeof(int), typeof(bool), typeof(bool)],
			8L,
			8,
			2,
			2,
			true,
			true);

		Assert.IsTrue(isCurrent);
	}

	[TestMethod]
	public void IsCompletionItemCurrent_AllowsUnstampedItemsButRejectsStaleOrIncompleteMetadata()
	{
		Assert.IsTrue(InvokePrivateStaticBooleanMethod(
			"IsCompletionItemCurrent",
			[typeof(long?), typeof(int), typeof(int?), typeof(int), typeof(bool), typeof(bool)],
			null,
			8,
			null,
			2,
			true,
			true));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"IsCompletionItemCurrent",
			[typeof(long?), typeof(int), typeof(int?), typeof(int), typeof(bool), typeof(bool)],
			8L,
			9,
			2,
			2,
			true,
			true));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"IsCompletionItemCurrent",
			[typeof(long?), typeof(int), typeof(int?), typeof(int), typeof(bool), typeof(bool)],
			8L,
			8,
			null,
			2,
			true,
			true));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"IsCompletionItemCurrent",
			[typeof(long?), typeof(int), typeof(int?), typeof(int), typeof(bool), typeof(bool)],
			8L,
			8,
			2,
			2,
			false,
			true));

		Assert.IsFalse(InvokePrivateStaticBooleanMethod(
			"IsCompletionItemCurrent",
			[typeof(long?), typeof(int), typeof(int?), typeof(int), typeof(bool), typeof(bool)],
			8L,
			8,
			2,
			2,
			true,
			false));
	}

	[TestMethod]
	public void NavigateToDefinitionAtCaretAsync_RaisesDefinitionNavigationRequestedForResolvedLocation()
	{
		RunInSta(() =>
		{
			var provider = new FakeLuaIntellisenseProvider
			{
				DefinitionResponse = new DefinitionLocation(
					new TextPositionRange(new TextPosition(4, 2), new TextPosition(4, 2)),
					DocumentUri.FromLocalPath(@"C:\Workspace\Definitions\spawn.lua"))
			};

			var editor = new LuaEditor(new Version(1, 0))
			{
				FilePath = @"C:\Workspace\Scripts\test.lua",
				Text = "spawn()",
				IntelliSenseProvider = provider,
				CaretOffset = 2
			};

			DefinitionLocation? navigatedLocation = null;

			editor.DefinitionNavigationRequested += location => navigatedLocation = location;

			Window window = ShowInHostWindow(editor);

			try
			{
				editor.NavigateToDefinitionAtCaretAsync().GetAwaiter().GetResult();
			}
			finally
			{
				window.Close();
			}

			Assert.IsNotNull(navigatedLocation);
			Assert.AreEqual(provider.DefinitionResponse!.DocumentUri, navigatedLocation.DocumentUri);
			Assert.AreEqual(provider.DefinitionResponse.TargetRange, navigatedLocation.TargetRange);
			Assert.AreEqual(provider.DefinitionResponse.SelectionRange, navigatedLocation.SelectionRange);
			Assert.AreEqual(1, provider.DefinitionRequests.Count);
			Assert.AreEqual(0, provider.DefinitionRequests[0].Position.Line);
			Assert.AreEqual(0, provider.DefinitionRequests[0].Position.Character);
		});
	}

	[TestMethod]
	public void NavigateToDefinitionAtCaretAsync_DoesNotRaiseEventWhenProviderReturnsNoDefinition()
	{
		RunInSta(() =>
		{
			var provider = new FakeLuaIntellisenseProvider();

			var editor = new LuaEditor(new Version(1, 0))
			{
				FilePath = @"C:\Workspace\Scripts\test.lua",
				Text = "spawn()",
				IntelliSenseProvider = provider,
				CaretOffset = 2
			};

			int navigationRequestCount = 0;

			editor.DefinitionNavigationRequested += _ => navigationRequestCount++;

			Window window = ShowInHostWindow(editor);

			try
			{
				editor.NavigateToDefinitionAtCaretAsync().GetAwaiter().GetResult();
			}
			finally
			{
				window.Close();
			}

			Assert.AreEqual(0, navigationRequestCount);
			Assert.AreEqual(1, provider.DefinitionRequests.Count);
		});
	}

	[TestMethod]
	public void RequestSignatureHelpAsync_RoutesRequestToProvider()
	{
		RunInSta(() =>
		{
			var provider = new FakeLuaIntellisenseProvider();

			var editor = new LuaEditor(new Version(1, 0))
			{
				FilePath = @"C:\Workspace\Scripts\test.lua",
				Text = "spawn(",
				IntelliSenseProvider = provider
			};

			Window window = ShowInHostWindow(editor);

			try
			{
				Task requestTask = (Task)(InvokeInstanceMethod(editor, "RequestSignatureHelpAsync", [typeof(int)], 6)
					?? throw new InvalidOperationException("Private instance method 'RequestSignatureHelpAsync' returned null."));

				requestTask.GetAwaiter().GetResult();

				// The editor routes the caret position to the signature-help provider. Popup
				// visibility is owned by the shared SignatureHelpController (see its tests).
				Assert.AreEqual(1, provider.SignatureRequests.Count);
				Assert.AreEqual(0, provider.SignatureRequests[0].Position.Line);
				Assert.AreEqual(6, provider.SignatureRequests[0].Position.Character);
			}
			finally
			{
				window.Close();
			}
		});
	}

	[TestMethod]
	public void RequestSignatureHelpAsync_ResolvedSignature_IsRequestedFromProvider()
	{
		RunInSta(() =>
		{
			var provider = new FakeLuaIntellisenseProvider
			{
				SignatureResponse = new SignatureHelpInformation(
					[new SignatureInformation(
						"spawn(room)",
						"Spawns an object.",
						activeParameter: SignatureActiveParameterSelection.At(0),
						parameters: [new ParameterInformation("room", "Room id.")])])
			};

			var editor = new LuaEditor(new Version(1, 0))
			{
				FilePath = @"C:\Workspace\Scripts\test.lua",
				Text = "spawn(",
				IntelliSenseProvider = provider
			};

			Window window = ShowInHostWindow(editor);

			try
			{
				Task requestTask = (Task)(InvokeInstanceMethod(editor, "RequestSignatureHelpAsync", [typeof(int)], 6)
					?? throw new InvalidOperationException("Private instance method 'RequestSignatureHelpAsync' returned null."));

				requestTask.GetAwaiter().GetResult();

				// The editor routes the caret position to the signature-help provider. Popup
				// visibility is owned by the shared SignatureHelpController (see its tests).
				Assert.AreEqual(1, provider.SignatureRequests.Count);
				Assert.AreEqual(0, provider.SignatureRequests[0].Position.Line);
				Assert.AreEqual(6, provider.SignatureRequests[0].Position.Character);
			}
			finally
			{
				window.Close();
			}
		});
	}

	private static bool InvokePrivateStaticBooleanMethod(string methodName, Type[] parameterTypes, params object?[] arguments)
	{
		return (bool)(InvokeStaticMethod(typeof(LuaEditor), methodName, parameterTypes, arguments)
			?? throw new InvalidOperationException($"Private static method '{methodName}' returned null."));
	}

	private static CompletionScopes GetCompletionScope(LuaEditor editor, int offset)
	{
		return (CompletionScopes)(InvokeInstanceMethod(editor, "GetCompletionScope", [typeof(int)], offset)
			?? throw new InvalidOperationException("Private instance method 'GetCompletionScope' returned null."));
	}

	private readonly record struct ProviderRequest(string FilePath, string Content, TextPosition Position);

	private sealed class FakeLuaIntellisenseProvider : FakeLanguageServerFeatureProvider
	{
		public HoverInformation? HoverResponse { get; set; }

		public DefinitionLocation? DefinitionResponse { get; set; }

		public SignatureHelpInformation? SignatureResponse { get; set; }

		public Func<ProviderRequest, CancellationToken, Task<SignatureHelpInformation?>>? SignatureHelpHandler { get; set; }

		public IReadOnlyList<CompletionItem> CompletionItems { get; set; } = [];

		public List<ProviderRequest> DefinitionRequests { get; } = [];

		public List<ProviderRequest> SignatureRequests { get; } = [];

		public override Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult(CompletionItems);

		public override Task<HoverInformation?> GetHoverAsync(HoverRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult(HoverResponse);

		public override Task<DefinitionLocation?> GetDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
		{
			DefinitionRequests.Add(new ProviderRequest(request.DocumentUri.LocalPath ?? request.DocumentUri.ToString(), request.DocumentText, PositionOf(request.DocumentText, request.SymbolOffset ?? 0)));
			return Task.FromResult(DefinitionResponse);
		}

		public override Task<SignatureHelpInformation?> GetSignatureHelpAsync(SignatureHelpRequest request, CancellationToken cancellationToken = default)
		{
			var providerRequest = new ProviderRequest(request.DocumentUri.LocalPath ?? request.DocumentUri.ToString(), request.DocumentText, PositionOf(request.DocumentText, request.CaretOffset));
			SignatureRequests.Add(providerRequest);

			if (SignatureHelpHandler is not null)
				return SignatureHelpHandler(providerRequest, cancellationToken);

			return Task.FromResult(SignatureResponse);
		}
	}
}