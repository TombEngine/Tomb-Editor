using System.Drawing;
using TombIDE.Core.Launching;

namespace TombIDE.Core.Tests.Launching;

/// <summary>
/// The Windows implementation of the launcher files ([START-LAUNCHER-UPDATE], plan step 4.7) on the real <c>PLAY.exe</c> that TombIDE brings: the facts come from its version resource, and a
/// replacement keeps the icon that the user gave the launcher. The tests find the bundled launcher in the repository and are inconclusive where it is not.
/// </summary>
[TestClass]
public class WindowsLauncherFilesTests
{
	private string _folder = null!;

	[TestInitialize]
	public void Create()
	{
		_folder = Path.Combine(Path.GetTempPath(), "tombide-launcher-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(_folder);
	}

	[TestCleanup]
	public void Delete()
		=> Directory.Delete(_folder, recursive: true);

	private static string FindTemplates()
	{
		for (string? directory = AppContext.BaseDirectory; directory is not null; directory = Path.GetDirectoryName(directory))
		{
			string candidate = Path.Combine(directory, "TombIDE", "TombIDE.Shared", "TIDE", "Templates");

			if (File.Exists(Path.Combine(candidate, "Shared", "PLAY.exe")))
				return candidate;
		}

		Assert.Inconclusive("The bundled launcher is not in the repository.");

		return string.Empty;
	}

	private static int[] Pixels(string file, IconSize size)
	{
		using Icon icon = IconUtilities.ExtractIcon(file, size);
		using Bitmap bitmap = icon.ToBitmap();

		var pixels = new int[bitmap.Width * bitmap.Height];

		for (int y = 0; y < bitmap.Height; y++)
		{
			for (int x = 0; x < bitmap.Width; x++)
				pixels[y * bitmap.Width + x] = bitmap.GetPixel(x, y).ToArgb();
		}

		return pixels;
	}

	[TestMethod]
	public void TheBundledLauncherIsOneThatTombIdeMade()
	{
		string bundled = Path.Combine(FindTemplates(), "Shared", "PLAY.exe");
		var files = new WindowsLauncherFiles();

		Assert.AreEqual("launch.exe", files.GetOriginalFileName(bundled));
		Assert.IsNotNull(files.GetProductVersion(bundled));
	}

	[TestMethod]
	public void AProgramThatIsNotThereHasNoFacts()
	{
		var files = new WindowsLauncherFiles();

		Assert.IsNull(files.GetOriginalFileName(Path.Combine(_folder, "missing.exe")));
		Assert.IsNull(files.GetProductVersion(Path.Combine(_folder, "missing.exe")));
	}

	[TestMethod]
	public void AReplacementKeepsTheIconOfTheOldLauncher()
	{
		string templates = FindTemplates();
		string bundled = Path.Combine(templates, "Shared", "PLAY.exe");
		string launcher = Path.Combine(_folder, "PLAY.exe");

		File.Copy(bundled, launcher);
		IconUtilities.InjectIcon(launcher, Path.Combine(templates, "Defaults", "Game Icons", "TR2.ico"));

		int[] before = Pixels(launcher, IconSize.Large);

		new WindowsLauncherFiles().ReplaceKeepingIcons(launcher, bundled);

		CollectionAssert.AreEqual(before, Pixels(launcher, IconSize.Large), "The icon that the user chose is still the icon of the launcher.");
		CollectionAssert.AreNotEqual(Pixels(bundled, IconSize.Large), Pixels(launcher, IconSize.Large), "The launcher is not the bundled one with its own icon.");
	}

	[TestMethod]
	public void ALauncherThatIsInUseIsLeftWhole()
	{
		string templates = FindTemplates();
		string bundled = Path.Combine(templates, "Shared", "PLAY.exe");
		string launcher = Path.Combine(_folder, "PLAY.exe");

		File.Copy(bundled, launcher);
		IconUtilities.InjectIcon(launcher, Path.Combine(templates, "Defaults", "Game Icons", "TR2.ico"));

		byte[] before = File.ReadAllBytes(launcher);

		// A running game holds its launcher open; a replacement must fail without touching it.
		Exception? failure = null;

		using (new FileStream(launcher, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			try
			{
				new WindowsLauncherFiles().ReplaceKeepingIcons(launcher, bundled);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				failure = exception;
			}
		}

		Assert.IsNotNull(failure, "A launcher in use cannot be replaced.");

		CollectionAssert.AreEqual(before, File.ReadAllBytes(launcher), "The launcher of the user is unchanged.");
		CollectionAssert.AreEqual(new[] { launcher }, Directory.GetFiles(_folder), "Nothing of the update is left beside the launcher.");
	}
}
