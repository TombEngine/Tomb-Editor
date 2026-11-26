using TombIDE.Fixtures;

namespace TombIDE.Characterization.Tests.Support;

/// <summary>
/// The fixture projects that the tests run over. A scenario key is an engine id, or an engine id and a layout variant separated by a colon
/// (<c>trle:custom-script-folder</c>). The same keys are the keys of the expected-results files.
/// </summary>
internal static class Scenarios
{
	public static IEnumerable<object[]> Engines
		=> EngineIds.All.Select(static id => new object[] { id });

	public static string EngineOf(string key)
		=> key.Split(':')[0];

	public static FixtureOptions OptionsOf(string key)
	{
		if (!key.Contains(':'))
			return new FixtureOptions();

		return key.Split(':')[1] switch
		{
			"custom-script-folder" => new FixtureOptions { CustomScriptFolder = "Custom Scripts" },
			"legacy-structure" => new FixtureOptions { LegacyStructure = true },
			"legacy-executable" => new FixtureOptions { LegacyExecutableName = true },
			"ten-without-bin" => new FixtureOptions { TenWithoutBin = true },
			"maps-folder" => new FixtureOptions { LevelsFolderName = "maps" },
			_ => throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown variant.")
		};
	}

	public static FixtureProject Create(FixtureWorkspace workspace, string key)
		=> workspace.CreateProject(EngineOf(key), OptionsOf(key));
}
