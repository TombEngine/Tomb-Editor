using Nickelony.Toolkit.LocalPaths;
using ICSharpCode.AvalonEdit.Document;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Completion;
using TombLib.Scripting.UI.Completion;
using TombLib.Scripting.TRX.Completion;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Tests;

[TestClass]
public class TRXCompletionSessionCoordinatorTests
{
	private sealed class StubCompletionProvider(IReadOnlyList<CompletionItem> items) : ICompletionProvider
	{
		private readonly IReadOnlyList<CompletionItem> _items = items;

		public Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult(_items);
	}

	private static TRXCompletionSessionCoordinator CreateCoordinator(params CompletionItem[] items)
	{
		return new(
			new StubCompletionProvider(items),
			new TextAnalysisService(),
			new CompletionManager(new TRXLineService()));
	}

	[TestMethod]
	public void GetCtrlSpaceDecision_FiltersThroughCompletionManager()
	{
		TRXCompletionSessionCoordinator coordinator = CreateCoordinator(
			new CompletionItem("\"title\": "),
			new CompletionItem("\"level\": "));

		CompletionSessionDirective decision = coordinator.GetCtrlSpaceDirectiveAsync(DocumentUri.Untitled("test"), new TextDocument("\"ti"), 3, false).GetAwaiter().GetResult();

		Assert.IsNotNull(decision.Items);
		Assert.AreEqual(1, decision.Items.Count);
		Assert.AreEqual("\"title\": ", decision.Items[0].InsertText);
		Assert.AreEqual(0, decision.ReplacementRange?.Offset);
		Assert.AreEqual(3, decision.ReplacementRange?.EndOffset);
	}

	[TestMethod]
	public void GetCtrlSpaceDecision_NoMatchingItems_ReportsNoMatches()
	{
		TRXCompletionSessionCoordinator coordinator = CreateCoordinator(new CompletionItem("\"title\": "));

		CompletionSessionDirective decision = coordinator.GetCtrlSpaceDirectiveAsync(DocumentUri.Untitled("test"), new TextDocument("\"zz"), 3, false).GetAwaiter().GetResult();

		// The provider returned candidates, but the typed word filtered all of them out, so the
		// kernel reports the NoMatches state instead of the plain None.
		Assert.AreEqual(CompletionSessionDirective.NoMatches, decision);
	}
}
