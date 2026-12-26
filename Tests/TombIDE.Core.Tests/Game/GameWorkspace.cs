using System.IO.Compression;
using TombIDE.Core;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// A templates folder of the tests (the pictures that the engine packages ship, generated and small) and fixture projects that have them installed, the way a new project has them.
/// </summary>
internal sealed class GameWorkspace : IDisposable
{
	public GameWorkspace()
	{
		Workspace = new FixtureWorkspace();
		TemplatesDirectory = Path.Combine(Workspace.Root, "templates");
		Resources = new IdeResources(TemplatesDirectory, Path.Combine(Workspace.Root, "assets"), Path.Combine(Workspace.Root, "ten"));

		WriteTemplates();
	}

	public FixtureWorkspace Workspace { get; }

	public string TemplatesDirectory { get; }

	public IdeResources Resources { get; }

	/// <summary>The picture that the package of a TRX game ships as its legal screen (a lossless WEBP).</summary>
	public static byte[] LegalPicture { get; } = TestImages.Webp(TestImages.Gradient(160, 90, blue: 10));

	/// <summary>The picture that the package of a TRX game ships as its menu image.</summary>
	public static byte[] MenuPicture { get; } = TestImages.Webp(TestImages.Gradient(160, 90, blue: 200));

	public static byte[] LoadingBitmap { get; } = TestImages.Bitmap24(TestImages.Gradient(64, 48, blue: 33));

	public static byte[] DefaultLogoPak { get; } = UkLogoPak.Pack(UkLogoPak.PixelsToRaw(TestImages.With(TestImages.Solid(512, 256, 0, 0, 0, 0), 100, 100, 220, 40, 40, 255)));

	public static byte[] TenLoadingPng { get; } = TestImages.Png(TestImages.Gradient(192, 108, blue: 5));

	public static byte[] TenMainPng { get; } = TestImages.Png(TestImages.Gradient(192, 108, blue: 6));

	public static byte[] TenLogoPng { get; } = TestImages.Png(TestImages.Gradient(96, 24, alpha: 200, blue: 7));

	/// <summary>
	/// Makes a fixture project of an engine and installs the pictures of its package: the game flow and the pictures of a TRX game, the screens of the Tomb Engine, or the files of a classic
	/// engine.
	/// </summary>
	/// <param name="engine">The id of the engine.</param>
	/// <param name="name">The name of the project.</param>
	/// <returns>The project.</returns>
	public Project CreateProject(string engine, string name = "Game Project")
		=> Documents.ProjectOf(CreateFixture(engine, name));

	/// <summary>
	/// Makes the fixture project of an engine with the pictures of its package installed, for a test that opens it as a session.
	/// </summary>
	/// <param name="engine">The id of the engine.</param>
	/// <param name="name">The name of the project.</param>
	/// <returns>The fixture project.</returns>
	public FixtureProject CreateFixture(string engine, string name = "Game Project")
	{
		FixtureProject fixture = Workspace.CreateProject(engine, new FixtureOptions { WithExternalLevel = false }, name);
		string root = fixture.Root;

		switch (engine)
		{
			case EngineIds.Tr1x:
				ZipFile.ExtractToDirectory(Path.Combine(TemplatesDirectory, "Presets", "TR1.zip"), root, overwriteFiles: true);
				break;

			case EngineIds.Tr2x:
				ZipFile.ExtractToDirectory(Path.Combine(TemplatesDirectory, "Presets", "TR2X.zip"), root, overwriteFiles: true);
				break;

			case EngineIds.Tr3x:
				ZipFile.ExtractToDirectory(Path.Combine(TemplatesDirectory, "Presets", "TR3X.zip"), root, overwriteFiles: true);
				break;

			case EngineIds.Ten:
				ZipFile.ExtractToDirectory(Path.Combine(TemplatesDirectory, "Shared", "TEN Resources.zip"), root, overwriteFiles: true);
				File.WriteAllText(Path.Combine(root, "Engine", "Scripts", "Gameflow.lua"), ReadRepositoryEntry("Presets/TEN.zip", "Engine/Scripts/Gameflow.lua"));
				break;

			default:
				File.WriteAllBytes(Path.Combine(root, "Engine", "load.bmp"), LoadingBitmap);
				_ = Directory.CreateDirectory(Path.Combine(root, "Engine", "data"));
				File.WriteAllBytes(Path.Combine(root, "Engine", "data", "uklogo.pak"), DefaultLogoPak);
				break;
		}

		return fixture;
	}

	/// <summary>The path of a file of the engine folder of a project.</summary>
	public static string Engine(Project project, string relativePath)
		=> Path.Combine(project.EngineRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));

	public static string ReadRepositoryEntry(string archive, string entry)
	{
		using ZipArchive zip = ZipFile.OpenRead(Path.Combine(RepositoryResources.TemplatesDirectory, archive));
		using var reader = new StreamReader(zip.GetEntry(entry)!.Open());

		return reader.ReadToEnd();
	}

	public void Dispose()
		=> Workspace.Dispose();

	private void WriteTemplates()
	{
		string defaults = Path.Combine(TemplatesDirectory, "Defaults", "TR4 Resources");

		_ = Directory.CreateDirectory(defaults);

		File.WriteAllBytes(Path.Combine(defaults, "load.bmp"), LoadingBitmap);
		File.WriteAllBytes(Path.Combine(defaults, "uklogo.pak"), DefaultLogoPak);

		WritePreset("TR1.zip", "tr1", "Engine/cfg/tr1/gameflow.json5", "legal.webp", "title.webp");
		WritePreset("TR2X.zip", "tr2", "Engine/cfg/tr2/gameflow.json5", "legal_eu.webp", "title_eu.webp");
		WritePreset("TR3X.zip", "tr3", "Engine/cfg/tr3/gameflow.json5", "legal_eu.webp", "title_eu.webp");

		_ = Zips.WriteBytes(
			Path.Combine(TemplatesDirectory, "Shared", "TEN Resources.zip"),
			[
				("Engine/Screens/loading.png", TenLoadingPng),
				("Engine/Screens/main.png", TenMainPng),
				("Engine/Textures/Logo.png", TenLogoPng)
			]);
	}

	private void WritePreset(string archive, string game, string gameflowEntry, string legal, string menu)
	{
		_ = game;

		string gameflow = ReadRepositoryEntry("Presets/" + archive, gameflowEntry);

		_ = Zips.WriteBytes(
			Path.Combine(TemplatesDirectory, "Presets", archive),
			[
				(gameflowEntry, System.Text.Encoding.UTF8.GetBytes(gameflow)),
				("Engine/data/images/" + legal, LegalPicture),
				("Engine/data/images/" + menu, MenuPicture)
			]);
	}
}
