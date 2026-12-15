using System.Text.Json;
using TombLib.Scripting.Building;
using TombLib.Scripting.Engines.Profiles;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Tests.Engines;

[TestClass]
public class ScriptIdJsonConverterFactoryTests
{
	private static readonly JsonSerializerOptions s_options = new() { Converters = { new ScriptIdJsonConverterFactory() } };

	[TestMethod]
	public void EveryIdentifierType_RoundTripsAsAString()
	{
		AssertRoundTrip(new ScriptLanguageId("lua"));
		AssertRoundTrip(new ScriptBuilderId("ngScripter"));
		AssertRoundTrip(new ScriptEngineProfileId("ten"));
		AssertRoundTrip(new ScriptIntegrationId("ten"));
		AssertRoundTrip(new CatalogSourceId("jsonTable"));
	}

	[TestMethod]
	public void OnlyTheIdentifierTypesAreConverted()
	{
		var factory = new ScriptIdJsonConverterFactory();

		Assert.IsFalse(factory.CanConvert(typeof(string)));
		Assert.IsFalse(factory.CanConvert(typeof(LanguageBinding)));
		Assert.IsTrue(factory.CanConvert(typeof(ScriptLanguageId)));
	}

	[TestMethod]
	public void AnEmptyOrNonStringIdentifier_IsAJsonException()
	{
		Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<ScriptLanguageId>("\"\"", s_options));
		Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<ScriptLanguageId>("\"  \"", s_options));
		Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<ScriptBuilderId>("5", s_options));
	}

	private static void AssertRoundTrip<TId>(TId id)
		where TId : class
	{
		string json = JsonSerializer.Serialize(id, s_options);

		Assert.AreEqual($"\"{id}\"", json);
		Assert.AreEqual(id, JsonSerializer.Deserialize<TId>(json, s_options));
	}
}
