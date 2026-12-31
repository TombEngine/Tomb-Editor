using System.IO.Compression;
using System.Text;
using TombIDE.Core;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Fixtures;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// An installation of the IDE in a folder of the test, small enough to install projects from quickly: the launcher, the splash settings and the icons are the real ones, the
/// layers and the assets are tiny stand-ins, the packages are made from the fixture projects, and the Tomb Engine API description is the real one (read in place).
/// </summary>
internal sealed class FakeInstallation
{
	private readonly FixtureWorkspace _workspace;

	private FakeInstallation(FixtureWorkspace workspace, IdeResources resources)
	{
		_workspace = workspace;
		Resources = resources;
	}

	public IdeResources Resources { get; }

	/// <summary>The marker that every layer archive has, below the project folder: <c>Layers/&lt;archive name&gt;.txt</c>.</summary>
	public static string LayerMarker(string archivePath)
		=> "Layers/" + Path.GetFileNameWithoutExtension(archivePath) + ".txt";

	public static FakeInstallation Create(FixtureWorkspace workspace)
	{
		string templates = workspace.PathOf("ide/Templates");
		string assets = workspace.PathOf("ide/Assets");
		string real = RepositoryResources.TemplatesDirectory;

		CopyFile(Path.Combine(real, "Shared", "PLAY.exe"), Path.Combine(templates, "Shared", "PLAY.exe"));
		CopyFile(Path.Combine(real, "Shared", "splash.xml"), Path.Combine(templates, "Shared", "splash.xml"));

		foreach (string icon in Directory.GetFiles(Path.Combine(real, "Defaults", "Game Icons"), "*.ico"))
			CopyFile(icon, Path.Combine(templates, "Defaults", "Game Icons", Path.GetFileName(icon)));

		foreach (EngineDefinition engine in EngineCatalog.BuiltIn.Engines)
		{
			foreach (string layer in engine.Install.Layers.Concat(engine.Install.FlepArchive is { } flep ? [flep] : []))
			{
				string path = Path.Combine(templates, layer);

				if (!File.Exists(path))
					WriteLayer(path);
			}
		}

		FixtureProjects.WriteText(assets, "Wads/TombEngine.wad2", "wad");
		FixtureProjects.WriteText(assets, "Textures/default.png", "texture");

		return new FakeInstallation(workspace, new IdeResources(templates, assets, RepositoryResources.TenApiDirectory));
	}

	/// <summary>
	/// Makes the package of an engine from a fixture project: its <c>Engine</c> folder and script folder, with a manifest at the root, and offers it through a file source.
	/// </summary>
	public async Task<(EnginePackage Package, IEnginePackageSource Source)> PackageAsync(string engineId, params (string Entry, string Content)[] extraEntries)
	{
		string path = BuildPackage(engineId, extraEntries);
		var source = new FilePackageSource(EngineCatalog.BuiltIn, path);

		return ((await source.ListAsync()).Single(), source);
	}

	/// <summary>
	/// Makes the zip file of the package of an engine, with the extra entries added.
	/// </summary>
	public string BuildPackage(string engineId, params (string Entry, string Content)[] extraEntries)
	{
		string name = "package-source-" + engineId + "-" + Guid.NewGuid().ToString("N")[..6];
		FixtureProject fixture = _workspace.CreateProject(engineId, new FixtureOptions { WithExternalLevel = false }, name);

		// What an engine package does not have: the project file, the launcher and the levels.
		File.Delete(fixture.TrprojPath);
		File.Delete(fixture.Absolute("PLAY.exe"));
		Directory.Delete(fixture.Absolute("Levels"), recursive: true);

		if (Directory.Exists(fixture.Absolute("Plugins")))
			Directory.Delete(fixture.Absolute("Plugins"), recursive: true);

		string zip = _workspace.PathOf("ide/Packages/" + engineId + "-" + Guid.NewGuid().ToString("N")[..6] + ".zip");

		_ = Directory.CreateDirectory(Path.GetDirectoryName(zip) ?? string.Empty);

		using (FileStream stream = File.Create(zip))
		using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
		{
			AddText(archive, PackageFiles.ManifestEntryName, "{ \"formatVersion\": 1, \"id\": \"" + engineId + "\", \"version\": \"1.0.0\", \"about\": \"About " + engineId + "\" }");

			foreach (string file in Directory.EnumerateFiles(fixture.Root, "*", SearchOption.AllDirectories))
				_ = archive.CreateEntryFromFile(file, Path.GetRelativePath(fixture.Root, file).Replace('\\', '/'));

			foreach ((string entry, string content) in extraEntries)
				AddText(archive, entry, content);
		}

		Directory.Delete(fixture.Root, recursive: true);

		return zip;
	}

	private static void WriteLayer(string path)
	{
		string stem = Path.GetFileNameWithoutExtension(path);
		var entries = new List<(string, string)> { (LayerMarker(path), stem) };

		if (stem.Contains("Audio", StringComparison.Ordinal))
		{
			entries.Add(("Engine/audio/000.wav", "sound"));
			entries.Add(("Engine/audio/005.wav", "sound"));
		}

		if (stem == "FLEP")
		{
			entries.Add(("Engine/flep.exe", "flep"));
			entries.Add(("Plugins/Plugin_FlexiblePatcher/Plugin_FlexiblePatcher.dll", "plugin"));
		}

		_ = Zips.Write(path, entries);
	}

	private static void CopyFile(string source, string destination)
	{
		_ = Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? string.Empty);
		File.Copy(source, destination, overwrite: true);
	}

	private static void AddText(ZipArchive archive, string name, string content)
	{
		ZipArchiveEntry entry = archive.CreateEntry(name);

		using Stream stream = entry.Open();
		stream.Write(Encoding.UTF8.GetBytes(content));
	}
}
