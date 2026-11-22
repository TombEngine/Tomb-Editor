using Nickelony.Toolkit.LocalPaths;
using ICSharpCode.AvalonEdit.Document;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Completion;
using TombLib.Scripting.GameFlowScript.Completion;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.UI.GameFlowScript.Completion;

namespace TombLib.Tests;

[TestClass]
public class GameFlowCompletionSessionCoordinatorTests
{
	private static GameFlowCompletionSessionCoordinator CreateCoordinator()
		=> new(new GameFlowCompletionProvider(), new GameFlowScriptLineService());

	[TestMethod]
	public void GetOpenDecision_EmptyDocument_ReturnsNone()
	{
		GameFlowCompletionSessionCoordinator coordinator = CreateCoordinator();

		CompletionSessionDirective decision = coordinator.GetOpenDirectiveAsync(DocumentUri.Untitled("test"), new TextDocument(string.Empty), 0, false).GetAwaiter().GetResult();

		Assert.AreEqual(CompletionSessionDirective.None, decision);
	}

	[TestMethod]
	public void GetOpenDecision_CaretAtStartOfSingleCharacterLine_ReturnsNone()
	{
		GameFlowCompletionSessionCoordinator coordinator = CreateCoordinator();

		CompletionSessionDirective decision = coordinator.GetOpenDirectiveAsync(DocumentUri.Untitled("test"), new TextDocument("A"), 0, false).GetAwaiter().GetResult();

		Assert.AreEqual(CompletionSessionDirective.None, decision);
	}

	[TestMethod]
	public void GetOpenDecision_FiltersItemsByTypedWord()
	{
		GameFlowCompletionSessionCoordinator coordinator = CreateCoordinator();

		CompletionSessionDirective decision = coordinator.GetOpenDirectiveAsync(DocumentUri.Untitled("test"), new TextDocument("T"), 1, false).GetAwaiter().GetResult();

		Assert.IsNotNull(decision.Items);
		Assert.IsTrue(decision.Items.All(item => item.InsertText.Contains("T", StringComparison.OrdinalIgnoreCase)));
		Assert.IsTrue(decision.Items.Any(item => item.InsertText == "TITLE: "));
		Assert.IsFalse(decision.Items.Any(item => item.InsertText == "LEVEL: "));
	}
}
