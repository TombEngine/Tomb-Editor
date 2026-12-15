using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Tests.Profiles;

[TestClass]
public class ScriptEngineProfileMatcherTests
{
	private const string ScriptFolder = @"C:\Projects\Level\Scripts";

	private static readonly ScriptLanguageId s_gameFlow = new("gameFlow");
	private static readonly ScriptLanguageId s_lua = new("lua");
	private static readonly ScriptLanguageId s_irisScript = new("irisScript");

	private static readonly LanguageBinding s_gameFlowBinding = new(s_gameFlow, ".", ["*.json5"], []);
	private static readonly LanguageBinding s_luaBinding = new(s_lua, ".", ["**/*.lua"], ["Engine/**"]);
	private static readonly LanguageBinding s_stringsBinding = new(s_irisScript, "Strings", ["*.txt"], []);

	[TestMethod]
	public void FindBinding_FileMatchingIncludeGlob_ReturnsItsBinding()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher(s_gameFlowBinding, s_luaBinding, s_stringsBinding);

		Assert.AreSame(s_gameFlowBinding, matcher.FindBinding(Path.Combine(ScriptFolder, "gameflow.json5")));
		Assert.AreSame(s_luaBinding, matcher.FindBinding(Path.Combine(ScriptFolder, "Levels", "Caves.lua")));
		Assert.AreSame(s_luaBinding, matcher.FindBinding(Path.Combine(ScriptFolder, "Main.lua")));
	}

	[TestMethod]
	public void FindBinding_BindingRootBelowTheScriptFolder_MatchesRelativeToThatRoot()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher(s_gameFlowBinding, s_stringsBinding);

		Assert.AreSame(s_stringsBinding, matcher.FindBinding(Path.Combine(ScriptFolder, "Strings", "english.txt")));
		Assert.IsNull(matcher.FindBinding(Path.Combine(ScriptFolder, "readme.txt")));
		Assert.IsNull(matcher.FindBinding(Path.Combine(ScriptFolder, "Other", "english.txt")));
	}

	[TestMethod]
	public void FindBinding_ExcludedFile_BelongsToNoBinding()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher(s_luaBinding);

		Assert.IsNull(matcher.FindBinding(Path.Combine(ScriptFolder, "Engine", "core.lua")));
		Assert.IsNull(matcher.FindBinding(Path.Combine(ScriptFolder, "Engine", "Deep", "core.lua")));
		Assert.AreSame(s_luaBinding, matcher.FindBinding(Path.Combine(ScriptFolder, "EngineNot", "core.lua")));
	}

	[TestMethod]
	public void IsFolderExcluded_AFolderThatEveryBindingOfItsRootExcludes_IsLeftOutInFull()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher(s_luaBinding);

		Assert.IsTrue(matcher.IsFolderExcluded(Path.Combine(ScriptFolder, "Engine")));
		Assert.IsTrue(matcher.IsFolderExcluded(Path.Combine(ScriptFolder, "Engine", "Deep")));
		Assert.IsFalse(matcher.IsFolderExcluded(Path.Combine(ScriptFolder, "EngineNot")), "A folder with a longer name is not the excluded one.");
		Assert.IsFalse(matcher.IsFolderExcluded(Path.Combine(ScriptFolder, "Levels")));
		Assert.IsFalse(matcher.IsFolderExcluded(ScriptFolder), "The root of a binding is never excluded.");
		Assert.IsFalse(matcher.IsFolderExcluded(@"C:\Elsewhere\Engine"), "A folder below no binding root is not the profile's to leave out.");
	}

	[TestMethod]
	public void IsFolderExcluded_AFolderThatAnotherBindingMayOwnFilesIn_IsNotExcluded()
	{
		var strings = new LanguageBinding(s_irisScript, ".", ["**/*.txt"], []);

		Assert.IsFalse(CreateMatcher(s_luaBinding, strings).IsFolderExcluded(Path.Combine(ScriptFolder, "Engine")), "The text files of the folder belong to the second binding.");
		Assert.IsTrue(CreateMatcher(s_luaBinding, s_stringsBinding).IsFolderExcluded(Path.Combine(ScriptFolder, "Engine")), "The second binding has another root, so the folder is below the root of the first only.");
	}

	[TestMethod]
	public void FindBinding_TwoBindingsMatch_FirstInProfileOrderWins()
	{
		var general = new LanguageBinding(s_lua, ".", ["*.lua"], []);
		var specific = new LanguageBinding(s_gameFlow, ".", ["Gameflow.lua"], []);
		string file = Path.Combine(ScriptFolder, "Gameflow.lua");

		Assert.AreSame(general, CreateMatcher(general, specific).FindBinding(file));
		Assert.AreSame(specific, CreateMatcher(specific, general).FindBinding(file));
	}

	[TestMethod]
	public void FindBinding_SameLanguageBoundTwice_EachRootOwnsItsFiles()
	{
		var first = new LanguageBinding(s_lua, "Game", ["**/*.lua"], []);
		var second = new LanguageBinding(s_lua, "Tools", ["**/*.lua"], []);
		ScriptEngineProfileMatcher matcher = CreateMatcher(first, second);

		Assert.AreSame(first, matcher.FindBinding(Path.Combine(ScriptFolder, "Game", "a.lua")));
		Assert.AreSame(second, matcher.FindBinding(Path.Combine(ScriptFolder, "Tools", "Sub", "b.lua")));
		Assert.IsNull(matcher.FindBinding(Path.Combine(ScriptFolder, "c.lua")));
	}

	[TestMethod]
	public void FindBinding_NoIncludeGlobs_OwnsNothing()
	{
		var binding = new LanguageBinding(s_lua, ".", [], []);

		Assert.IsNull(CreateMatcher(binding).FindBinding(Path.Combine(ScriptFolder, "a.lua")));
	}

	[TestMethod]
	public void FindBinding_FileOutsideTheBindingRoot_BelongsToNoBinding()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher(s_luaBinding);

		Assert.IsNull(matcher.FindBinding(@"C:\Projects\Level\Other\a.lua"));
		Assert.IsNull(matcher.FindBinding(@"C:\Projects\Level\ScriptsX\a.lua"));
		Assert.IsNull(matcher.FindBinding(@"D:\Scripts\a.lua"));
		Assert.IsNull(matcher.FindBinding(ScriptFolder));
	}

	[TestMethod]
	public void FindBinding_RelativeOrEmptyPath_BelongsToNoBinding()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher(s_luaBinding);

		Assert.IsNull(matcher.FindBinding("a.lua"));
		Assert.IsNull(matcher.FindBinding(string.Empty));
	}

	[TestMethod]
	public void FindBinding_FileInTheStateFolder_BelongsToNoBinding()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher(s_luaBinding);

		Assert.IsNull(matcher.FindBinding(Path.Combine(ScriptFolder, ".tide", "state", "a.lua")));
		Assert.IsNull(matcher.FindBinding(Path.Combine(ScriptFolder, ".TIDE", "a.lua")));
		Assert.AreSame(s_luaBinding, matcher.FindBinding(Path.Combine(ScriptFolder, ".tidex", "a.lua")));
	}

	[TestMethod]
	public void FindBinding_CaseInsensitivePolicy_IgnoresCaseInGlobsAndFolders()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher(s_luaBinding);

		Assert.AreSame(s_luaBinding, matcher.FindBinding(Path.Combine(ScriptFolder.ToUpperInvariant(), "A.LUA")));
		Assert.IsNull(matcher.FindBinding(Path.Combine(ScriptFolder, "ENGINE", "a.lua")));
	}

	[TestMethod]
	public void FindBinding_CaseSensitivePolicy_DistinguishesCaseInGlobs()
	{
		var matcher = new ScriptEngineProfileMatcher(CreateProfile(s_luaBinding), ScriptFolder, LocalPathComparisonPolicy.CaseSensitive);

		Assert.AreSame(s_luaBinding, matcher.FindBinding(Path.Combine(ScriptFolder, "a.lua")));
		Assert.IsNull(matcher.FindBinding(Path.Combine(ScriptFolder, "a.LUA")));
	}

	[TestMethod]
	public void FindTriggeredBuilders_ReturnsMatchingBuildersInProfileOrder()
	{
		var first = new BuilderBinding(new("ngScripter"), ["Script.txt", "Includes/**/*.txt"]);
		var second = new BuilderBinding(new("ngCenter"), ["*.txt"]);
		var third = new BuilderBinding(new("tr4Script"), ["*.lua"]);
		ScriptEngineProfileMatcher matcher = CreateMatcher([s_gameFlowBinding], [first, second, third]);

		CollectionAssert.AreEqual(new[] { first, second }, matcher.FindTriggeredBuilders(Path.Combine(ScriptFolder, "Script.txt")).ToArray());
		string nestedInclude = Path.Combine(ScriptFolder, "Includes", "Sub", "a.txt");

		CollectionAssert.AreEqual(new[] { first, second }, matcher.FindTriggeredBuilders(nestedInclude).ToArray());
		CollectionAssert.AreEqual(new[] { second }, matcher.FindTriggeredBuilders(Path.Combine(ScriptFolder, "english.txt")).ToArray());
		CollectionAssert.AreEqual(new[] { third }, matcher.FindTriggeredBuilders(Path.Combine(ScriptFolder, "a.lua")).ToArray());
	}

	[TestMethod]
	public void FindTriggeredBuilders_NoMatchOrOutsideTheScriptFolder_ReturnsEmpty()
	{
		var builder = new BuilderBinding(new("ngScripter"), ["Script.txt"]);
		ScriptEngineProfileMatcher matcher = CreateMatcher([s_gameFlowBinding], [builder]);

		Assert.AreEqual(0, matcher.FindTriggeredBuilders(Path.Combine(ScriptFolder, "other.json")).Count);
		Assert.AreEqual(0, matcher.FindTriggeredBuilders(@"C:\Elsewhere\Script.txt").Count);
		Assert.AreEqual(0, matcher.FindTriggeredBuilders("Script.txt").Count);
	}

	[TestMethod]
	public void FindTriggeredBuilders_BuilderWithoutTriggers_NeverTriggers()
	{
		var builder = new BuilderBinding(new("manual"), []);

		Assert.AreEqual(0, CreateMatcher([s_gameFlowBinding], [builder]).FindTriggeredBuilders(Path.Combine(ScriptFolder, "Script.txt")).Count);
	}

	[TestMethod]
	public void IsRequiredFile_ListedFileInTheScriptFolder_ReturnsTrue()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher([s_gameFlowBinding], [], "script.txt", "english.txt", "Levels/Intro.lua");

		Assert.IsTrue(matcher.IsRequiredFile(Path.Combine(ScriptFolder, "Script.txt")));
		Assert.IsTrue(matcher.IsRequiredFile(Path.Combine(ScriptFolder, "ENGLISH.TXT")));
		Assert.IsTrue(matcher.IsRequiredFile(Path.Combine(ScriptFolder, "Levels", "Intro.lua")));
	}

	[TestMethod]
	public void IsRequiredFile_ProfileWritesTheFileWithBackslashes_StillMatches()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher([s_luaBinding], [], @"Levels\Intro.lua", @"\Gameflow.lua");

		Assert.IsTrue(matcher.IsRequiredFile(Path.Combine(ScriptFolder, "Levels", "Intro.lua")));
		Assert.IsTrue(matcher.IsRequiredFile(Path.Combine(ScriptFolder, "Gameflow.lua")));
	}

	[TestMethod]
	public void IsRequiredFile_OtherFileOrOtherFolder_ReturnsFalse()
	{
		ScriptEngineProfileMatcher matcher = CreateMatcher([s_gameFlowBinding], [], "script.txt");

		Assert.IsFalse(matcher.IsRequiredFile(Path.Combine(ScriptFolder, "other.txt")));
		Assert.IsFalse(matcher.IsRequiredFile(Path.Combine(ScriptFolder, "Sub", "script.txt")));
		Assert.IsFalse(matcher.IsRequiredFile(@"C:\Elsewhere\script.txt"));
		Assert.IsFalse(matcher.IsRequiredFile(ScriptFolder));
	}

	[TestMethod]
	public void Constructor_RelativeScriptFolder_Throws()
		=> Assert.ThrowsException<ArgumentException>(() => new ScriptEngineProfileMatcher(CreateProfile(s_luaBinding), "Scripts"));

	[TestMethod]
	[DataRow("..")]
	[DataRow("Strings/../..")]
	[DataRow(@"C:\Elsewhere")]
	public void Constructor_BindingRootOutsideTheScriptFolder_Throws(string rootFolder)
	{
		var binding = new LanguageBinding(s_lua, rootFolder, ["**/*.lua"], []);

		Assert.ThrowsException<ArgumentException>(() => new ScriptEngineProfileMatcher(CreateProfile(binding), ScriptFolder));
	}

	[TestMethod]
	public void FindBinding_BindingRootSpelledWithDotsAndBackslashes_MatchesLikeThePlainSpelling()
	{
		var binding = new LanguageBinding(s_irisScript, @".\Strings\", ["*.txt"], []);
		ScriptEngineProfileMatcher matcher = CreateMatcher(binding);

		Assert.AreSame(binding, matcher.FindBinding(Path.Combine(ScriptFolder, "Strings", "english.txt")));
	}

	private static ScriptEngineProfileMatcher CreateMatcher(params LanguageBinding[] bindings)
		=> CreateMatcher(bindings, []);

	private static ScriptEngineProfileMatcher CreateMatcher(LanguageBinding[] bindings, BuilderBinding[] builders, params string[] requiredFiles)
	{
		var profile = new ScriptEngineProfile(new("test"), bindings, builders, requiredFiles, [], null);

		return new ScriptEngineProfileMatcher(profile, ScriptFolder, LocalPathComparisonPolicy.CaseInsensitive);
	}

	private static ScriptEngineProfile CreateProfile(params LanguageBinding[] bindings)
		=> new(new("test"), bindings, [], [], [], null);
}
