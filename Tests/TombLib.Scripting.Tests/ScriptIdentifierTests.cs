using System.Reflection;
using TombLib.Scripting.Building;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Tests;

/// <summary>
/// Every identifier of the scripting libraries has the same shape: a sealed record class with a validated, get-only
/// text and ordinal equality (no usable default value, and no way to confuse a builder id with a language id).
/// </summary>
[TestClass]
public class ScriptIdentifierTests
{
	[TestMethod]
	public void ScriptEngineProfileId_HasTheCommonShape()
		=> AssertIdentifier(static value => new ScriptEngineProfileId(value), static id => id.Value);

	[TestMethod]
	public void ScriptBuilderId_HasTheCommonShape()
		=> AssertIdentifier(static value => new ScriptBuilderId(value), static id => id.Value);

	[TestMethod]
	public void ScriptIntegrationId_HasTheCommonShape()
		=> AssertIdentifier(static value => new ScriptIntegrationId(value), static id => id.Value);

	[TestMethod]
	public void CatalogSourceId_HasTheCommonShape()
		=> AssertIdentifier(static value => new CatalogSourceId(value), static id => id.Value);

	[TestMethod]
	public void ScriptLanguageId_HasTheCommonShape()
		=> AssertIdentifier(static value => new ScriptLanguageId(value), static id => id.Value);

	[TestMethod]
	public void IdentifiersOfDifferentKinds_AreDifferentTypes()
	{
		object builder = new ScriptBuilderId("lua");
		object language = new ScriptLanguageId("lua");

		Assert.AreNotEqual(builder, language);
	}

	private static void AssertIdentifier<TId>(Func<string, TId> create, Func<TId, string> valueOf)
		where TId : class
	{
		Assert.ThrowsException<ArgumentException>(() => create(" "));
		Assert.ThrowsException<ArgumentException>(() => create(string.Empty));
		Assert.ThrowsException<ArgumentNullException>(() => create(null!));

		TId id = create("alpha");

		Assert.AreEqual("alpha", valueOf(id));
		Assert.AreEqual("alpha", id.ToString());
		Assert.AreEqual(create("alpha"), id);
		Assert.AreEqual(create("alpha").GetHashCode(), id.GetHashCode());
		Assert.AreNotEqual(create("Alpha"), id);

		Assert.IsTrue(typeof(TId).IsSealed);
		Assert.IsFalse(typeof(TId).IsValueType);
		Assert.IsNull(typeof(TId).GetProperty("Value", BindingFlags.Public | BindingFlags.Instance)?.SetMethod);
	}
}
