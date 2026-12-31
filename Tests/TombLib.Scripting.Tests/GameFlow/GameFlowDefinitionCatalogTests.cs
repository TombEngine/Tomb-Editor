using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.GameFlowScript.Hover;
using TombLib.Scripting.GameFlowScript.Navigation;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.GameFlowScript.Types;

namespace TombLib.Scripting.Tests;

[TestClass]
public class GameFlowDefinitionCatalogTests
{
	[TestMethod]
	public void SectionHover_ProvidesDefinitionDiscriminator()
	{
		var hoverProvider = new GameFlowHoverProvider();
		HoverInformation? hoverInfo = hoverProvider.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), "TITLE:\nLEVEL: Caves", 1));

		Assert.IsNotNull(hoverInfo);
		Assert.AreEqual(new GameFlowObjectDiscriminator(GameFlowObjectType.Section), hoverInfo.DefinitionDiscriminator);

		var lineService = new GameFlowScriptLineService();
		var documentService = new GameFlowScriptDocumentService(lineService);
		var definitionProvider = new GameFlowDefinitionProvider(documentService);
		var request = new DefinitionRequest(DocumentUri.Untitled("test"), "TITLE:\nLEVEL: Caves", hoverInfo.SymbolName!, hoverInfo.DefinitionDiscriminator);

		DefinitionLocation? definition = definitionProvider.GetDefinition(request);

		Assert.IsNotNull(definition);
		Assert.AreEqual(0, definition.TargetRange.Start.Line);
	}

	[TestMethod]
	public void Definitions_AreLoadedFromBundledJson()
	{
		Assert.IsTrue(GameFlowDefinitionCatalog.Sections.Count > 0);
		Assert.IsTrue(GameFlowDefinitionCatalog.Properties.Count > 0);
		Assert.IsTrue(GameFlowDefinitionCatalog.Constants.Count > 0);
	}

	[TestMethod]
	public void DefinitionProvider_RequiresGameFlowDiscriminator()
	{
		var lineService = new GameFlowScriptLineService();
		var documentService = new GameFlowScriptDocumentService(lineService);
		var definitionProvider = new GameFlowDefinitionProvider(documentService);
		const string document = "TITLE:\nLEVEL: Caves";

		Assert.IsNull(definitionProvider.GetDefinition(new DefinitionRequest(DocumentUri.Untitled("test"), document, "TITLE")));
		Assert.IsNull(definitionProvider.GetDefinition(new DefinitionRequest(DocumentUri.Untitled("test"), document, "TITLE", new UnrecognizedDiscriminator())));

		DefinitionLocation? location = definitionProvider.GetDefinition(
			new DefinitionRequest(DocumentUri.Untitled("test"), document, "TITLE", new GameFlowObjectDiscriminator(GameFlowObjectType.Section)));

		Assert.IsNotNull(location);
		Assert.AreEqual(0, location!.TargetRange.Start.Line);
	}

	private sealed record UnrecognizedDiscriminator : DefinitionDiscriminator;
}
