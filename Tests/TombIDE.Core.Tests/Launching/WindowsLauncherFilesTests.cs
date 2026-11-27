using Nickelony.Toolkit.NativeIcons;
using System.Buffers.Binary;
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
	private static string[] Images(IconImageSet icon)
		=> [.. icon.Select(static image => image.Width + "x" + image.Height + "@" + image.BitsPerPixel + ":" + Convert.ToHexString(image.Data.Span))];

	private static string[] Images(string file)
		=> Images(ExecutableIconReader.Read(file) ?? throw new AssertFailedException("The program has no icon."));

	// The icon of the launcher as the IDE gives it: the images of the .ico file, written into the program by the icon writer of the Toolkit.
	private static void InjectIcon(string program, string iconFile)
		=> File.WriteAllBytes(program, ExecutableIconWriter.Replace(File.ReadAllBytes(program), IconFileCodec.Decode(File.ReadAllBytes(iconFile))));

	// A program that carries a certificate table, as a signed one does: a block of bytes after the image, and the security directory that points at it. The bytes are no real signature, which
	// the icon writer cannot tell and does not check.
	private static byte[] Signed(byte[] program)
	{
		int header = BinaryPrimitives.ReadInt32LittleEndian(program.AsSpan(0x3C));
		int optional = header + 24;
		int directories = optional + (BinaryPrimitives.ReadUInt16LittleEndian(program.AsSpan(optional)) == 0x20B ? 112 : 96);
		int certificate = (program.Length + 7) & ~7;
		byte[] result = new byte[certificate + 16];

		program.CopyTo(result, 0);
		BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(directories + 32), certificate);
		BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(directories + 36), 16);

		return result;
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
	public void TheBundledLauncherTakesAnIconThatItReadsBackWithEverySize()
	{
		string templates = FindTemplates();
		string launcher = Path.Combine(_folder, "PLAY.exe");
		IconImageSet icon = IconFileCodec.Decode(File.ReadAllBytes(Path.Combine(templates, "Defaults", "Game Icons", "TombEngine.ico")));

		File.Copy(Path.Combine(templates, "Shared", "PLAY.exe"), launcher);

		Assert.IsNull(ExecutableIconReader.Read(launcher), "The bundled launcher has no icon of its own.");

		InjectIcon(launcher, Path.Combine(templates, "Defaults", "Game Icons", "TombEngine.ico"));

		IconImageSet written = ExecutableIconReader.Read(launcher) ?? throw new AssertFailedException("The launcher has no icon.");

		CollectionAssert.AreEqual(Images(icon), Images(written), "The launcher reads back the icon that it was given, byte for byte.");
		Assert.IsTrue(written.Any(static image => image.BitsPerPixel == 32), "The images keep their alpha channel.");

		foreach (int size in new[] { 16, 32, 48, 256 })
			Assert.IsTrue(written.Any(image => image.Width == size), size + " px");

		Assert.AreEqual("launch.exe", new WindowsLauncherFiles().GetOriginalFileName(launcher), "The version resource is still there.");
	}

	[TestMethod]
	public void AReplacementOfASignedLauncherKeepsItsIcons()
	{
		string templates = FindTemplates();
		string bundled = Path.Combine(templates, "Shared", "PLAY.exe");
		string launcher = Path.Combine(_folder, "PLAY.exe");

		File.Copy(bundled, launcher);
		InjectIcon(launcher, Path.Combine(templates, "Defaults", "Game Icons", "TR2.ico"));
		File.WriteAllBytes(launcher, Signed(File.ReadAllBytes(launcher)));

		string[] before = Images(launcher);

		new WindowsLauncherFiles().ReplaceKeepingIcons(launcher, bundled);

		CollectionAssert.AreEqual(before, Images(launcher));
	}

	[TestMethod]
	public void ASignedBundledLauncherIsReportedAndTheOldLauncherIsLeftWhole()
	{
		string templates = FindTemplates();
		string bundled = Path.Combine(_folder, "bundled.exe");
		string launcher = Path.Combine(_folder, "PLAY.exe");

		File.WriteAllBytes(bundled, Signed(File.ReadAllBytes(Path.Combine(templates, "Shared", "PLAY.exe"))));
		File.Copy(Path.Combine(templates, "Shared", "PLAY.exe"), launcher);
		InjectIcon(launcher, Path.Combine(templates, "Defaults", "Game Icons", "TR2.ico"));

		byte[] before = File.ReadAllBytes(launcher);

		// The writer does not strip the signature to make room for an icon: it refuses, and nothing is replaced.
		// (The writer throws a NotSupportedException of its own type, so the assertion is on the base type.)
		NotSupportedException? refusal = null;

		try
		{
			new WindowsLauncherFiles().ReplaceKeepingIcons(launcher, bundled);
		}
		catch (NotSupportedException exception)
		{
			refusal = exception;
		}

		Assert.IsNotNull(refusal, "A signed launcher is reported.");
		StringAssert.Contains(refusal.Message, "signed");

		CollectionAssert.AreEqual(before, File.ReadAllBytes(launcher), "The launcher of the user is unchanged.");
		CollectionAssert.AreEquivalent(new[] { bundled, launcher }, Directory.GetFiles(_folder), "Nothing of the update is left beside the launcher.");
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
