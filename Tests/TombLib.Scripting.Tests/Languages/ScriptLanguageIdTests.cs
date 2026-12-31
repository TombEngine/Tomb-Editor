using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Tests.Languages;

[TestClass]
public class ScriptLanguageIdTests
{
	[TestMethod]
	[DataRow("")]
	[DataRow(" ")]
	[DataRow("\t")]
	public void Constructor_EmptyOrWhiteSpace_Throws(string value)
		=> Assert.ThrowsException<ArgumentException>(() => new ScriptLanguageId(value));

	[TestMethod]
	public void Constructor_Null_Throws()
		=> Assert.ThrowsException<ArgumentNullException>(() => new ScriptLanguageId(null!));

	[TestMethod]
	public void Value_IsTheIdentifierText()
	{
		var id = new ScriptLanguageId("lua");

		Assert.AreEqual("lua", id.Value);
		Assert.AreEqual("lua", id.ToString());
	}

	[TestMethod]
	public void Equality_IsOrdinalAndCaseSensitive()
	{
		Assert.AreEqual(new ScriptLanguageId("lua"), new ScriptLanguageId("lua"));
		Assert.AreEqual(new ScriptLanguageId("lua").GetHashCode(), new ScriptLanguageId("lua").GetHashCode());
		Assert.AreNotEqual(new ScriptLanguageId("lua"), new ScriptLanguageId("Lua"));
	}

	[TestMethod]
	public void Id_WorksAsADictionaryKey()
	{
		var map = new Dictionary<ScriptLanguageId, string> { [new("lua")] = "Lua" };

		Assert.AreEqual("Lua", map[new ScriptLanguageId("lua")]);
		Assert.IsFalse(map.ContainsKey(new ScriptLanguageId("Lua")));
	}

	[TestMethod]
	public void Id_IsAReferenceType_SoThereIsNoUsableDefaultValue()
	{
		Assert.IsFalse(typeof(ScriptLanguageId).IsValueType);
		Assert.IsNull(default(ScriptLanguageId));
	}

	[TestMethod]
	public void Id_HasNoWayToChangeTheValueAfterConstruction()
	{
		var property = typeof(ScriptLanguageId).GetProperty(nameof(ScriptLanguageId.Value));

		Assert.IsNotNull(property);
		Assert.IsNull(property.SetMethod, "A with expression must not be able to build an invalid identifier.");
	}
}
