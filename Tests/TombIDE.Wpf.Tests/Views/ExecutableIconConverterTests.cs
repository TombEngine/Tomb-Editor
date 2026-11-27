using System.Globalization;
using System.Windows.Media.Imaging;
using TombIDE.Wpf.Imaging;
using TombIDE.Wpf.Tests.Infrastructure;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The icon that the shell shows for a program (sidebar shortcuts, the loading surface): the icon of the file as Windows shows it, at 48 px, frozen so that any thread can use it; a program that
/// is not there gives no image.
/// </summary>
[TestClass]
public class ExecutableIconConverterTests
{
	private static object? Convert(string path)
		=> new ExecutableIconConverter().Convert(path, typeof(BitmapSource), null, CultureInfo.InvariantCulture);

	[TestMethod]
	public void AProgramGivesItsIconAt48Pixels()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		WpfTestHost.Run(() =>
		{
			var icon = Convert(program) as BitmapSource;

			Assert.IsNotNull(icon, "The program has an icon.");
			Assert.AreEqual(48, icon.PixelWidth);
			Assert.AreEqual(48, icon.PixelHeight);
			Assert.IsTrue(icon.IsFrozen);
		});
	}

	[TestMethod]
	public void AProgramThatIsNotThereGivesNoImage()
		=> WpfTestHost.Run(() => Assert.IsNull(Convert(Path.Combine(Path.GetTempPath(), "no-such-program-" + Guid.NewGuid().ToString("N") + ".exe"))));

	[TestMethod]
	public void NoPathGivesNoImage()
		=> WpfTestHost.Run(() =>
		{
			Assert.IsNull(Convert(string.Empty));
			Assert.IsNull(new ExecutableIconConverter().Convert(null, typeof(BitmapSource), null, CultureInfo.InvariantCulture));
		});
}
