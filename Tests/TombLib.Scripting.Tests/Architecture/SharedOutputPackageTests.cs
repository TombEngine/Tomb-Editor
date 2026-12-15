using System.Text.Json;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Every application project copies its dependencies into one shared output folder, so a package that two projects resolve
/// to different versions is a race: the last writer wins and a later incremental build can leave the older DLL behind (seen
/// with NLog and System.IO.Pipelines, which broke the Tomb IDE at start-up). The versions come from properties in
/// <c>Directory.Build.props</c>; these tests read the restore results and fail when a project drifts.
/// </summary>
[TestClass]
public class SharedOutputPackageTests
{
	private static readonly string[] s_guardedPackages = ["NLog", "System.IO.Pipelines", "System.Text.Json", "System.Text.Encodings.Web"];

	private static readonly string[] s_guardedPrefixes = ["Microsoft.Extensions."];

	[TestMethod]
	public void SharedOutputProjects_ResolveOneVersionOfTheGuardedPackages()
	{
		Dictionary<string, Dictionary<string, List<string>>> versions = ReadResolvedVersions();

		string[] drift = [.. versions
			.Where(static package => package.Value.Count > 1)
			.Select(static package => $"{package.Key}: " + string.Join("; ", package.Value.Select(static version => $"{version.Key} in {string.Join(", ", version.Value)}")))];

		Assert.AreEqual(0, drift.Length, "Pin the version through Directory.Build.props: " + string.Join(" | ", drift));
	}

	[TestMethod]
	public void SharedOutputProjects_ResolveNLog5AndPipelines10()
	{
		Dictionary<string, Dictionary<string, List<string>>> versions = ReadResolvedVersions();

		CollectionAssert.AreEqual(new[] { "5.5.0" }, versions["NLog"].Keys.ToArray());
		CollectionAssert.AreEqual(new[] { "10.0.13" }, versions["System.IO.Pipelines"].Keys.ToArray());
	}

	private static Dictionary<string, Dictionary<string, List<string>>> ReadResolvedVersions()
	{
		string root = ScriptingAssemblies.FindRepositoryRoot();
		Dictionary<string, Dictionary<string, List<string>>> result = new(StringComparer.Ordinal);

		foreach (string assets in EnumerateSharedOutputAssets(root))
		{
			string project = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(assets)) ?? string.Empty);

			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(assets));

			foreach (JsonProperty library in document.RootElement.GetProperty("libraries").EnumerateObject())
			{
				int slash = library.Name.IndexOf('/');
				string id = library.Name[..slash];

				if (!s_guardedPackages.Contains(id, StringComparer.Ordinal) && !s_guardedPrefixes.Any(prefix => id.StartsWith(prefix, StringComparison.Ordinal)))
					continue;

				if (!result.TryGetValue(id, out Dictionary<string, List<string>>? byVersion))
					result[id] = byVersion = [];

				string version = library.Name[(slash + 1)..];

				if (!byVersion.TryGetValue(version, out List<string>? projects))
					byVersion[version] = projects = [];

				projects.Add(project);
			}
		}

		return result;
	}

	private static IEnumerable<string> EnumerateSharedOutputAssets(string root)
	{
		// The test projects, the demos and the build tools write to their own output folders (Directory.Build.props).
		string[] skipped = [".Tests", "Demo", "Example", "NgXmlBuilder", "LuaApiBuilder", "Modernization Archive", "Extraction", "Tools"];

		return Directory.EnumerateFiles(root, "project.assets.json", SearchOption.AllDirectories)
			.Where(static file => file.EndsWith(Path.Combine("obj", "project.assets.json"), StringComparison.Ordinal))
			.Where(file => !skipped.Any(name => Path.GetRelativePath(root, file).Contains(name, StringComparison.Ordinal)))
			.Where(file => !Path.GetRelativePath(root, file).StartsWith("Build", StringComparison.Ordinal));
	}
}
