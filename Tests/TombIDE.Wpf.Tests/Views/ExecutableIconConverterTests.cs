using System.Globalization;
using System.Windows.Automation.Peers;
using System.Windows.Media.Imaging;
using TombIDE.Wpf.Controls;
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
	[DataRow(16)]
	[DataRow(32)]
	public void TheParameterAsksForAFrameOfItsOwnSize(int size)
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		WpfTestHost.Run(() =>
		{
			var icon = new ExecutableIconConverter().Convert(program, typeof(BitmapSource), size.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) as BitmapSource;

			Assert.IsNotNull(icon);
			Assert.AreEqual(size, icon.PixelWidth, "The icon has the size of the parameter, not the default 48.");
		});
	}

	[TestMethod]
	public void AnIconReadOffTheUiThreadIsKeptForItsPathAndSizeOnly()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		string copy = Path.Combine(Path.GetTempPath(), "icon-cache-" + Guid.NewGuid().ToString("N") + ".exe");

		File.Copy(program, copy);

		try
		{
			Assert.IsFalse(ExecutableIconConverter.TryGetCached(copy, 16, out _), "Nothing was read yet.");

			BitmapSource? icon = ExecutableIconConverter.LoadAsync(copy, 16).GetAwaiter().GetResult();

			Assert.IsNotNull(icon);
			Assert.IsTrue(icon.IsFrozen, "The icon belongs to no thread.");
			Assert.IsTrue(ExecutableIconConverter.TryGetCached(copy, 16, out BitmapSource? kept));
			Assert.AreSame(icon, kept);
			Assert.IsFalse(ExecutableIconConverter.TryGetCached(copy, 32, out _), "Another size is another frame.");

			WpfTestHost.Run(() => Assert.AreEqual(16, icon.PixelWidth, "The icon can be used on the UI thread."));
		}
		finally
		{
			File.Delete(copy);
		}
	}

	[TestMethod]
	public void RowsThatAskForTheirIconsTogetherAreAllAnswered()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		string folder = Path.Combine(Path.GetTempPath(), "icon-together-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(folder);

		try
		{
			string[] copies = [.. Enumerable.Range(0, 12).Select(index => Path.Combine(folder, "PLAY" + index + ".exe"))];

			foreach (string copy in copies)
				File.Copy(program, copy);

			// The list of the switcher starts the reads of all its rows at once, on pool threads.
			BitmapSource?[] icons = Task.WhenAll(copies.Select(copy => ExecutableIconConverter.LoadAsync(copy, 32))).GetAwaiter().GetResult();

			Assert.IsTrue(icons.All(static icon => icon is { PixelWidth: 32 }), "Every row got its 32 px icon: " + string.Join(", ", icons.Select(static icon => icon?.PixelWidth.ToString() ?? "none")));
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	[TestMethod]
	public void AProgramThatIsWrittenAgainOrAppearsLaterIsReadAgain()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		string path = Path.Combine(Path.GetTempPath(), "icon-stamp-" + Guid.NewGuid().ToString("N") + ".exe");

		try
		{
			// A launcher that is not there yet: the miss is kept while it is missing, and not after it appears.
			Assert.IsNull(ExecutableIconConverter.LoadAsync(path, 32).GetAwaiter().GetResult());
			Assert.IsTrue(ExecutableIconConverter.TryGetCached(path, 32, out BitmapSource? miss) && miss is null);

			File.Copy(program, path);

			Assert.IsFalse(ExecutableIconConverter.TryGetCached(path, 32, out _), "The launcher appeared: the old miss does not count.");
			Assert.IsNotNull(ExecutableIconConverter.LoadAsync(path, 32).GetAwaiter().GetResult());
			Assert.IsTrue(ExecutableIconConverter.TryGetCached(path, 32, out _));

			// The launcher was written again (its icon was changed): the icon is read again.
			File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(5));

			Assert.IsFalse(ExecutableIconConverter.TryGetCached(path, 32, out _), "The file was written after the icon was read.");
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public void TheIconImageShowsTheIconOfTheProgramAfterTheReadAndTheLogoWhenThereIsNone()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		WpfTestHost.Run(() =>
		{
			var none = new ExecutableIconImage { IconSize = 32 };
			var missing = new ExecutableIconImage { IconSize = 16, LauncherPath = Path.Combine(Path.GetTempPath(), "no-such-program-" + Guid.NewGuid().ToString("N") + ".exe") };
			var real = new ExecutableIconImage { IconSize = 32, LauncherPath = program };

			Assert.AreEqual(32, real.Width, "The element has the size of the icon.");
			Assert.IsNotNull(none.Source, "A row with no program shows the logo at once.");

			WpfTestHost.WaitUntil(() => real.Source is not null && missing.Source is not null, "the icons to be read");

			Assert.AreNotSame(none.Source, real.Source);
			Assert.AreSame(none.Source, missing.Source, "A program that has no icon shows the logo.");
			Assert.IsTrue(real.Source.IsFrozen);
		});
	}

	[TestMethod]
	public void TheIconImageIsDecorationForAScreenReader() => WpfTestHost.Run(() =>
	{
		AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(new ExecutableIconImage { LauncherPath = Path.Combine(Environment.SystemDirectory, "notepad.exe") });

		Assert.IsFalse(peer.IsControlElement(), "The row names the project: the picture is not a control for a screen reader.");
		Assert.IsFalse(peer.IsContentElement(), "Nor a content element.");
	});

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
