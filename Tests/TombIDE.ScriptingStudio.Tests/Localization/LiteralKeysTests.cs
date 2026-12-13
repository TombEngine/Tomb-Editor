using System.IO;
using System.Text.RegularExpressions;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Languages.GameFlow;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Languages.Lua;
using TombIDE.ScriptingStudio.Languages.Trx;
using TombIDE.ScriptingStudio.Settings;
using TombLib.WPF.Services;

namespace TombIDE.ScriptingStudio.Tests.Localization;

/// <summary>
/// The string table covers the studio: every key that a source file of the studio writes out in full has an entry in the English table. A key that the table lacks reads as the last
/// word of its path ("Started"), and the arguments of its format are lost.
/// </summary>
[TestClass]
public partial class LiteralKeysTests
{
	// A key as a string literal of C# ("~TombIDE.Build.Output.Started"), or as the argument of the Localize markup extension in XAML.
	[GeneratedRegex("\"(?<key>~TombIDE\\.[A-Za-z0-9_.]+)\"|Localize\\s+(?<key>~TombIDE\\.[A-Za-z0-9_.]+)", RegexOptions.CultureInvariant)]
	private static partial Regex KeyPattern();

	[TestInitialize]
	public void LoadTheTable()
		=> _ = TombLib.WPF.AppLocalization.Instance.LoadLanguage("en");

	[TestMethod]
	public void EveryKeyThatTheStudioWritesOut_HasAnEntryInTheEnglishTable()
	{
		string project = FindStudioProject();
		var localization = new LocalizationService();
		var missing = new SortedSet<string>(StringComparer.Ordinal);
		IReadOnlySet<string> settingKeys = GetSettingKeys();
		int found = 0;

		foreach (string file in Directory.EnumerateFiles(project, "*.*", SearchOption.AllDirectories).Where(static path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".xaml", StringComparison.Ordinal)))
		{
			if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
				continue;

			foreach (Match match in KeyPattern().Matches(File.ReadAllText(file)))
			{
				string key = match.Groups["key"].Value;

				// The start of a key that the code finishes at run time ("~TombIDE.Panes." + id) is no key.
				if (key.EndsWith('.'))
					continue;

				found++;

				if (localization.TryGet(key, out _))
					continue;

				// The key of a setting names a pair: the table holds its Title and its Description (the options pages and the settings file ask for them).
				if (IsKeyOfASetting(key, settingKeys, tableKey => localization.TryGet(tableKey, out _)))
					continue;

				missing.Add(key + "  (" + Path.GetFileName(file) + ")");
			}
		}

		Assert.IsTrue(found > 100, "The scan found the keys of the studio.");
		Assert.AreEqual(0, missing.Count, "Keys that TombIDE.json lacks: " + string.Join(", ", missing));
	}

	[TestMethod]
	public void TheExemptionOfTheSettings_NeedsTheKeyOfADeclaredSetting_AndBothItsTitleAndItsDescription()
	{
		var localization = new LocalizationService();
		IReadOnlySet<string> settingKeys = GetSettingKeys();

		Assert.IsTrue(settingKeys.Contains("~TombIDE.Settings.agent.enabled"), "The agent settings are declared in the registry.");
		Assert.IsTrue(IsKeyOfASetting("~TombIDE.Settings.agent.enabled", settingKeys, Has), "A declared setting with a title and a description is accepted.");

		// A key that no setting declares is no exemption, even when the table holds a Title for it (the lookup of the bare key renders the raw key).
		Assert.IsFalse(IsKeyOfASetting("~TombIDE.Settings.agent.enabled.Typo", settingKeys, static _ => true));
		Assert.IsFalse(IsKeyOfASetting("~TombIDE.Settings.notASetting", settingKeys, static _ => true));

		// A declared setting whose table lacks the Description is not accepted: the pair must be complete.
		Assert.IsFalse(IsKeyOfASetting("~TombIDE.Settings.agent.enabled", settingKeys, static tableKey => tableKey.EndsWith(".Title", StringComparison.Ordinal)));

		bool Has(string tableKey)
			=> localization.TryGet(tableKey, out _);
	}

	// The keys that the settings of the studio are declared with: the key of the title and of the description is this key with ".Title" and ".Description" behind it.
	private static IReadOnlySet<string> GetSettingKeys()
		=> StudioSettings.All
			.Concat(EditorSettings.All)
			.Concat(AgentSettings.All)
			.Concat(IrisScriptSettings.All)
			.Concat(GameFlowSettings.All)
			.Concat(LuaSettings.All)
			.Concat(TrxSettings.All)
			.Where(static descriptor => descriptor.Title.Key.EndsWith(".Title", StringComparison.Ordinal)
				&& descriptor.Description.Key == descriptor.Title.Key[..^".Title".Length] + ".Description")
			.Select(static descriptor => descriptor.Title.Key[..^".Title".Length])
			.ToHashSet(StringComparer.Ordinal);

	private static bool IsKeyOfASetting(string key, IReadOnlySet<string> settingKeys, Func<string, bool> tableHas)
		=> settingKeys.Contains(key) && tableHas(key + ".Title") && tableHas(key + ".Description");

	private static string FindStudioProject()
	{
		for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			string candidate = Path.Combine(directory.FullName, "TombIDE", "TombIDE.ScriptingStudio");

			if (File.Exists(Path.Combine(candidate, "TombIDE.ScriptingStudio.csproj")))
				return candidate;
		}

		throw new DirectoryNotFoundException("The source folder of the studio was not found above the test binaries.");
	}
}
