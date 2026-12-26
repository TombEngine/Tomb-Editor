using System.Text.Json;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Tests.Profiles;

[TestClass]
public class CatalogSourceTests
{
	[TestMethod]
	public void Source_OverTheLanguageServiceCatalog_NeedsNoDataFolder()
	{
		var source = new CatalogSource(new CatalogSourceId("ngReference"), new ScriptLanguageId("irisScript"));

		Assert.IsNull(source.Options);
		Assert.AreEqual("irisScript", source.Language?.Value);
	}

	[TestMethod]
	public void Source_WithDataFolder_CarriesItInItsOptions()
	{
		using JsonDocument document = JsonDocument.Parse(@"{ ""dataFolder"": ""IrisScript/Tr4"" }");

		var source = new CatalogSource(new CatalogSourceId("jsonTable"), Options: document.RootElement.Clone());

		Assert.IsNull(source.Language);
		Assert.AreEqual("IrisScript/Tr4", source.Options?.GetProperty("dataFolder").GetString());
	}
}
