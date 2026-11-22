using Nickelony.Toolkit.LocalPaths;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using TombLib.Scripting.TRX.Navigation;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.Tests.TRX.Navigation;

/// <summary>
/// Direct tests for <see cref="TRXDefinitionProvider"/>.
/// </summary>
[TestClass]
public class TRXDefinitionProviderTests
{
	private readonly TRXDefinitionProvider _definitionProvider = new(new TRXDocumentService(new TRXLineService()));

	[TestMethod]
	public void GetDefinition_KnownLevelTitle_ReturnsLocation()
	{
		const string document = "\"title\": \"Caves\"";
		DefinitionLocation? location = _definitionProvider.GetDefinition(new DefinitionRequest(DocumentUri.Untitled("test"), document, "Caves"));

		Assert.IsNotNull(location);
		Assert.AreEqual(0, location!.TargetRange.Start.Line);
	}

	[TestMethod]
	public void GetDefinition_LevelCommentName_ReturnsLocation()
	{
		const string document = "// Level 1: Caves";
		DefinitionLocation? location = _definitionProvider.GetDefinition(new DefinitionRequest(DocumentUri.Untitled("test"), document, "Caves"));

		Assert.IsNotNull(location);
		Assert.AreEqual(0, location!.TargetRange.Start.Line);
	}

	[TestMethod]
	public void GetDefinition_UnknownLevel_ReturnsNull()
	{
		const string document = "\"title\": \"Caves\"";
		DefinitionLocation? location = _definitionProvider.GetDefinition(new DefinitionRequest(DocumentUri.Untitled("test"), document, "Atlantis"));

		Assert.IsNull(location);
	}

	[TestMethod]
	public void GetDefinition_EmptySymbolName_ReturnsNull()
	{
		const string document = "\"title\": \"Caves\"";
		DefinitionLocation? location = _definitionProvider.GetDefinition(new DefinitionRequest(DocumentUri.Untitled("test"), document, " "));

		Assert.IsNull(location);
	}
}
