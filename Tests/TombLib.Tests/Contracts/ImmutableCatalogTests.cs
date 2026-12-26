using System.Text.Json;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.TRX.Resources;

namespace TombLib.Tests;

[TestClass]
public class ImmutableCatalogTests
{
	[TestMethod]
	public void Keywords_Values_IsReadOnly()
	{
		Assert.ThrowsException<NotSupportedException>(() => ((ICollection<string>)Keywords.Values).Add("custom"));
	}

	[TestMethod]
	public void Keywords_RemovedConstants_IsReadOnly()
	{
		Assert.ThrowsException<NotSupportedException>(() => ((ICollection<RemovedKeyword>)Keywords.RemovedConstants).Add(default));
	}

	[TestMethod]
	public void Keywords_RemovedProperties_IsReadOnly()
	{
		Assert.ThrowsException<NotSupportedException>(() => ((ICollection<RemovedKeyword>)Keywords.RemovedProperties).Add(default));
	}

	[TestMethod]
	public void GameFlowDefinitionSet_Collections_AreOwnedAndReadOnly()
	{
		var source = new List<string> { "Level" };
		var set = new GameFlowDefinitionSet([], [], [], source);

		source.Add("Injected");

		Assert.AreEqual(1, set.Properties.Count);
		Assert.ThrowsException<NotSupportedException>(() => ((ICollection<string>)set.Properties).Add("custom"));
	}

	[TestMethod]
	public void GameFlowDefinitionSet_DeserializesFromPascalCaseJson()
	{
		string json = """{"SpecialProperties":["DESCRIPTION"],"Sections":["TITLE"],"Constants":["LAVA"],"Properties":["path"]}""";
		GameFlowDefinitionSet? set = JsonSerializer.Deserialize<GameFlowDefinitionSet>(json);

		Assert.IsNotNull(set);
		Assert.AreEqual(1, set!.Sections.Count);
		Assert.AreEqual("TITLE", set.Sections[0]);
		Assert.AreEqual("LAVA", set.Constants[0]);
		Assert.AreEqual("path", set.Properties[0]);
	}
}
