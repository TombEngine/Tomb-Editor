using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Tests.Profiles;

[TestClass]
public class BindingKeyTests
{
	private static readonly ScriptLanguageId s_lua = new("lua");
	private static readonly ScriptLanguageId s_trx = new("trx");

	[TestMethod]
	public void Normalize_RelativeRoots_AreWrittenWithSlashesAndNoDotSegments()
	{
		Assert.AreEqual(string.Empty, BindingRoot.Normalize("."));
		Assert.AreEqual(string.Empty, BindingRoot.Normalize("./"));
		Assert.AreEqual(string.Empty, BindingRoot.Normalize(string.Empty));
		Assert.AreEqual("Scripts", BindingRoot.Normalize("Scripts"));
		Assert.AreEqual("Scripts", BindingRoot.Normalize(@".\Scripts\"));
		Assert.AreEqual("Game/Core", BindingRoot.Normalize(@"Game\\Core"));
		Assert.AreEqual("Game/Core", BindingRoot.Normalize("./Game//./Core/"));
	}

	[TestMethod]
	[DataRow("..")]
	[DataRow("../Other")]
	[DataRow("Game/../Other")]
	[DataRow(@"Game\..")]
	[DataRow(@"C:\Elsewhere")]
	[DataRow("C:Elsewhere")]
	[DataRow("/Elsewhere")]
	[DataRow(@"\Elsewhere")]
	[DataRow(@"\\server\share")]
	public void Normalize_RootedOrEscapingRoot_Throws(string rootFolder)
		=> Assert.ThrowsException<ArgumentException>(() => BindingRoot.Normalize(rootFolder));

	[TestMethod]
	public void Key_SameBindingReadTwice_IsEqualEvenThoughTheRecordsAreNot()
	{
		var first = new LanguageBinding(s_lua, "Scripts", ["**/*.lua"], ["Engine/**"]);
		var second = new LanguageBinding(s_lua, "Scripts", ["**/*.lua"], ["Engine/**"]);

		Assert.AreNotEqual(first, second, "Record equality compares the glob lists by reference.");
		Assert.AreEqual(first.Key, second.Key);
		Assert.AreEqual(first.Key.GetHashCode(), second.Key.GetHashCode());
	}

	[TestMethod]
	public void Key_IgnoresGlobsAndOptions()
	{
		var first = new LanguageBinding(s_lua, ".", ["*.lua"], []);
		var second = new LanguageBinding(s_lua, "./", ["**/*.lua"], ["Engine/**"]);

		Assert.AreEqual(first.Key, second.Key);
	}

	[TestMethod]
	public void Key_DifferentRootOrLanguage_IsDifferent()
	{
		var scripts = new LanguageBinding(s_lua, "Scripts", [], []);
		var levels = new LanguageBinding(s_lua, "Levels", [], []);
		var trx = new LanguageBinding(s_trx, "Scripts", [], []);

		Assert.AreNotEqual(scripts.Key, levels.Key);
		Assert.AreNotEqual(scripts.Key, trx.Key);
	}

	[TestMethod]
	public void Key_RootDifferingOnlyInSpellingOrCase_IsTheSameBinding()
	{
		var first = new LanguageBinding(s_lua, @"Game\Core", [], []);
		var second = new LanguageBinding(s_lua, "game/core/", [], []);

		Assert.AreEqual(first.Key, second.Key);
		Assert.AreEqual(first.Key.GetHashCode(), second.Key.GetHashCode());
	}

	[TestMethod]
	public void Key_SameLanguageBoundTwice_GivesTwoKeys()
	{
		HashSet<BindingKey> keys = [new LanguageBinding(s_lua, "A", [], []).Key, new LanguageBinding(s_lua, "B", [], []).Key];

		Assert.AreEqual(2, keys.Count);
	}

	[TestMethod]
	public void Key_InvalidRoot_Throws()
	{
		var binding = new LanguageBinding(s_lua, "..", [], []);

		Assert.ThrowsException<ArgumentException>(() => binding.Key);
	}

	[TestMethod]
	public void ToString_NamesTheLanguageAndTheRoot()
	{
		Assert.AreEqual("lua", new LanguageBinding(s_lua, ".", [], []).Key.ToString());
		Assert.AreEqual("lua:Game/Core", new LanguageBinding(s_lua, "Game/Core", [], []).Key.ToString());
	}
}
