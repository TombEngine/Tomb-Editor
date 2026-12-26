using System.IO;
using TombLib.Scripting.Lua.Server;

namespace TombLib.Scripting.Tests;

[TestClass]
public sealed class LuaProjectConfigurationTests
{
	private static string Root()
	{
		string root = Path.Combine(Path.GetTempPath(), "luarc-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(root);

		return root;
	}

	[TestMethod]
	public void TheLibraryFolders_AreReadFromTheFlatKey_WithCommentsAndTrailingCommas()
	{
		string root = Root();

		File.WriteAllText(Path.Combine(root, ".luarc.json"), "{\n\t// stubs\n\t\"workspace.library\": [ \".API\", \"..\\\\Shared\", ],\n\t\"diagnostics\": { \"disable\": [ \"duplicate-set-field\" ] },\n}\n");

		IReadOnlyList<string> folders = LuaProjectConfiguration.ReadLibraryFolders(root);

		CollectionAssert.AreEqual(new[] { Path.Combine(root, ".API"), Path.GetFullPath(Path.Combine(root, "..", "Shared")) }, folders.ToArray());
	}

	[TestMethod]
	public void TheLibraryFolders_AreReadFromTheNestedForm_Too()
	{
		string root = Root();

		File.WriteAllText(Path.Combine(root, ".luarc.json"), "{ \"workspace\": { \"library\": [ \"stubs\" ] } }");

		Assert.AreEqual(Path.Combine(root, "stubs"), LuaProjectConfiguration.ReadLibraryFolders(root).Single());
	}

	[TestMethod]
	[DataRow(null)]
	[DataRow("")]
	[DataRow("not json")]
	[DataRow("[ 1, 2 ]")]
	[DataRow("{ \"workspace.library\": \"stubs\" }")]
	[DataRow("{ \"workspace.library\": [ 1, null ] }")]
	public void AMissingOrUnreadableFile_HasNoLibraryFolders_AndNeverThrows(string? content)
	{
		string root = Root();

		if (content is not null)
			File.WriteAllText(Path.Combine(root, ".luarc.json"), content);

		Assert.AreEqual(0, LuaProjectConfiguration.ReadLibraryFolders(root).Count);
	}

	[TestMethod]
	public void AFile_IsInTheLibrary_OnlyBelowAFolder_AndNotBesideItWithTheSamePrefix()
	{
		string root = Root();
		IReadOnlyList<string> folders = [Path.Combine(root, ".API")];

		Assert.IsTrue(LuaProjectConfiguration.IsInLibrary(Path.Combine(root, ".API", "sub", "a.lua"), folders));
		Assert.IsTrue(LuaProjectConfiguration.IsInLibrary(Path.Combine(root, ".api", "a.lua"), folders), "Windows paths compare ignoring case.");
		Assert.IsFalse(LuaProjectConfiguration.IsInLibrary(Path.Combine(root, ".APIExtra", "a.lua"), folders));
		Assert.IsFalse(LuaProjectConfiguration.IsInLibrary(Path.Combine(root, "level.lua"), folders));
	}
}
