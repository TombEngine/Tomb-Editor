using Nickelony.Toolkit.NativeIcons;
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

	// The images of the icon of a program: the size, the colour depth and the bytes of each.
	private static string[] Images(string file)
		=> [.. (ExecutableIconReader.Read(file) ?? throw new AssertFailedException("The program has no icon.")).Select(static image => image.Width + "x" + image.Height + "@" + image.BitsPerPixel + ":" + Convert.ToHexString(image.Data.Span))];

	// The icon of the launcher as the old IDE gave it. The icon writer of the Toolkit cannot grow the resource section of the bundled launcher (its headers are full).
	private static void InjectIcon(string program, string iconFile)
		=> IconUtilities.InjectIcon(program, iconFile);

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
		InjectIcon(launcher, Path.Combine(templates, "Defaults", "Game Icons", "TR2.ico"));

		string[] before = Images(launcher);

		new WindowsLauncherFiles().ReplaceKeepingIcons(launcher, bundled);

		CollectionAssert.AreEqual(before, Images(launcher), "The icon that the user chose is still the icon of the launcher, every size of it, byte for byte.");
		CollectionAssert.AreNotEqual(File.ReadAllBytes(bundled), File.ReadAllBytes(launcher), "The launcher is not the bundled one, which has no icon of its own.");
	}

	[TestMethod]
	public void TheIconOfTheOldLauncherHasTheFourSizesThatTheIdeKeeps()
	{
		string templates = FindTemplates();
		string bundled = Path.Combine(templates, "Shared", "PLAY.exe");
		string launcher = Path.Combine(_folder, "PLAY.exe");

		File.Copy(bundled, launcher);
		InjectIcon(launcher, Path.Combine(templates, "Defaults", "Game Icons", "TR2.ico"));

		new WindowsLauncherFiles().ReplaceKeepingIcons(launcher, bundled);

		int[] sizes = [.. ExecutableIconReader.Read(launcher)!.Select(static image => image.Width).Distinct().Order()];

		foreach (int size in new[] { 16, 32, 48, 256 })
			CollectionAssert.Contains(sizes, size);
	}

	[TestMethod]
	public void ALauncherWhoseIconCannotBeReadIsReplacedByTheBundledOneAsItIs()
	{
		string bundled = Path.Combine(FindTemplates(), "Shared", "PLAY.exe");
		string launcher = Path.Combine(_folder, "PLAY.exe");

		// Not a program: its icon cannot be read, so the new launcher is the bundled one as it is.
		File.WriteAllText(launcher, "not a program");

		new WindowsLauncherFiles().ReplaceKeepingIcons(launcher, bundled);

		CollectionAssert.AreEqual(File.ReadAllBytes(bundled), File.ReadAllBytes(launcher));
	}

	[TestMethod]
	public void ALauncherThatIsInUseIsLeftWhole()
	{
		string templates = FindTemplates();
		string bundled = Path.Combine(templates, "Shared", "PLAY.exe");
		string launcher = Path.Combine(_folder, "PLAY.exe");

		File.Copy(bundled, launcher);
		InjectIcon(launcher, Path.Combine(templates, "Defaults", "Game Icons", "TR2.ico"));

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
