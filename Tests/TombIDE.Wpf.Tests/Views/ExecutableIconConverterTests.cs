using Nickelony.Toolkit.NativeIcons;
using System.Globalization;
using System.Security.AccessControl;
using System.Security.Principal;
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
			// A launcher that is not there yet is not remembered: a path that was only stale for a moment is asked again.
			Assert.IsNull(ExecutableIconConverter.LoadAsync(path, 32).GetAwaiter().GetResult());
			Assert.IsFalse(ExecutableIconConverter.TryGetCached(path, 32, out _));

			File.Copy(program, path);

			Assert.IsFalse(ExecutableIconConverter.TryGetCached(path, 32, out _), "The launcher appeared: nothing was read for it yet.");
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
	public void TheCacheKeepsTheMostRecentlyUsedEntriesUpToItsCapacity()
	{
		var cache = new BoundedCache<string, int>(3, StringComparer.OrdinalIgnoreCase);

		cache.Set("a", 1);
		cache.Set("b", 2);
		cache.Set("c", 3);

		Assert.IsTrue(cache.TryGet("A", out int a), "The comparer of the keys is used.");
		Assert.AreEqual(1, a);

		cache.Set("d", 4);

		Assert.AreEqual(3, cache.Count);
		Assert.IsFalse(cache.TryGet("b", out _), "The least recently used entry went.");
		Assert.IsTrue(cache.TryGet("a", out _) && cache.TryGet("c", out _) && cache.TryGet("d", out _));
	}

	[TestMethod]
	public void TheFirstValueThatIsKeptForAKeyIsTheOneEveryLaterAddGets()
	{
		var cache = new BoundedCache<string, string>(2);
		string first = new('x', 3);
		string second = new('x', 3);

		Assert.AreSame(first, cache.GetOrAdd("a", first));
		Assert.AreSame(first, cache.GetOrAdd("a", second), "A value that was read at the same time as the kept one is dropped.");

		_ = cache.GetOrAdd("b", "b");
		_ = cache.GetOrAdd("a", second);
		_ = cache.GetOrAdd("c", "c");

		Assert.IsTrue(cache.TryGet("a", out string? kept) && ReferenceEquals(first, kept), "Adding marks the kept entry as the most recently used.");
		Assert.IsFalse(cache.TryGet("b", out _), "The least recently used entry went.");
	}

	[TestMethod]
	public void ManyProgramsAndSizesOfOneProgramAreAnsweredAndTheSizesShareTheIconResources()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		string path = Path.Combine(Path.GetTempPath(), "icon-sizes-" + Guid.NewGuid().ToString("N") + ".exe");

		File.Copy(program, path);

		try
		{
			BitmapSource?[] icons = Task.WhenAll(new[] { 16, 32, 48 }.Select(size => ExecutableIconConverter.LoadAsync(path, size))).GetAwaiter().GetResult();

			CollectionAssert.AreEqual(new[] { 16, 32, 48 }, icons.Select(static icon => icon?.PixelWidth ?? 0).ToArray(), "Each size has a frame of its own.");
			Assert.IsTrue(ExecutableIconConverter.TryGetCached(path, 16, out _) && ExecutableIconConverter.TryGetCached(path, 48, out _));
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
	public void AProgramWhoseResourceDirectoryListsItselfIsAnsweredWithoutAnError()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		string path = CopyWithRootThatListsItself(program);

		try
		{
			// The fixture is what it claims to be: the library refuses the loop.
			_ = Assert.ThrowsException<InvalidDataException>(() => ExecutableIconReader.Read(path));

			BitmapSource?[] icons = Task.WhenAll(new[] { 16, 32, 48 }.Select(size => ExecutableIconConverter.LoadAsync(path, size))).GetAwaiter().GetResult();

			// The answer is the icon of the shell for the file or none (the view shows the logo); the refusal reaches nobody.
			Assert.IsTrue(icons.All(static icon => icon is null || icon.IsFrozen));
			Assert.IsTrue(ExecutableIconConverter.TryGetCached(path, 16, out _) && ExecutableIconConverter.TryGetCached(path, 48, out _), "The answer is kept for the file as it was written.");
			WpfTestHost.Run(() => _ = Convert(path));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public void AProgramThatCannotBeReadIsAnsweredWithoutAnError()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		string path = Path.Combine(Path.GetTempPath(), "icon-denied-" + Guid.NewGuid().ToString("N") + ".exe");

		File.Copy(program, path);

		var file = new FileInfo(path);
		var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User ?? throw new InvalidOperationException("The user has no identity."), FileSystemRights.ReadData, AccessControlType.Deny);

		try
		{
			// The file can be listed and measured, but not opened for reading.
			FileSystemAclExtensions.SetAccessControl(file, BuildDenied(file, deny));

			try
			{
				_ = ExecutableIconReader.Read(path);
				Assert.Inconclusive("The account can read a file that it was denied (a backup or administrator right).");
			}
			catch (UnauthorizedAccessException) { }

			BitmapSource?[] icons = Task.WhenAll(new[] { 16, 32 }.Select(size => ExecutableIconConverter.LoadAsync(path, size))).GetAwaiter().GetResult();

			Assert.IsTrue(icons.All(static icon => icon is null || icon.IsFrozen));
			WpfTestHost.Run(() => _ = Convert(path));
		}
		finally
		{
			// The rights come back first, so that the delete does not depend on them, and the delete runs whatever the restore does.
			try
			{
				FileSecurity security = FileSystemAclExtensions.GetAccessControl(file);

				_ = security.RemoveAccessRule(deny);
				FileSystemAclExtensions.SetAccessControl(file, security);
			}
			finally
			{
				File.Delete(path);
			}
		}
	}

	[TestMethod]
	public void AProgramThatAnotherProcessHoldsOpenIsAnsweredWithoutAnError()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		string path = Path.Combine(Path.GetTempPath(), "icon-held-" + Guid.NewGuid().ToString("N") + ".exe");

		File.Copy(program, path);

		try
		{
			using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

			_ = Assert.ThrowsException<IOException>(() => ExecutableIconReader.Read(path));

			BitmapSource?[] icons = Task.WhenAll(new[] { 16, 32 }.Select(size => ExecutableIconConverter.LoadAsync(path, size))).GetAwaiter().GetResult();

			Assert.IsTrue(icons.All(static icon => icon is null || icon.IsFrozen));
		}
		finally
		{
			File.Delete(path);
		}
	}

	private static FileSecurity BuildDenied(FileInfo file, FileSystemAccessRule deny)
	{
		FileSecurity security = FileSystemAclExtensions.GetAccessControl(file);

		security.AddAccessRule(deny);

		return security;
	}

	// A copy of a program whose resource directory has one entry, the icon group, and that entry lists the directory itself: the tree has no end.
	private static string CopyWithRootThatListsItself(string program)
	{
		byte[] image = File.ReadAllBytes(program);
		int pe = BitConverter.ToInt32(image, 0x3C);
		int sections = BitConverter.ToUInt16(image, pe + 6);
		int optional = pe + 24;
		int sectionTable = optional + BitConverter.ToUInt16(image, pe + 20);
		int directories = optional + (BitConverter.ToUInt16(image, optional) == 0x20B ? 112 : 96);
		uint resourceAddress = BitConverter.ToUInt32(image, directories + (2 * 8));

		if (resourceAddress == 0)
			throw new AssertInconclusiveException("The program " + program + " has no resource directory.");

		for (int i = 0; i < sections; i++)
		{
			int header = sectionTable + (i * 40);
			uint address = BitConverter.ToUInt32(image, header + 12);
			uint length = Math.Max(BitConverter.ToUInt32(image, header + 8), BitConverter.ToUInt32(image, header + 16));

			if (resourceAddress < address || resourceAddress >= address + length)
				continue;

			uint rawPointer = BitConverter.ToUInt32(image, header + 20);
			uint rawSize = BitConverter.ToUInt32(image, header + 16);
			long root = rawPointer + (resourceAddress - address);

			if (root + 24 > rawPointer + rawSize || root + 24 > image.Length)
				throw new AssertInconclusiveException("The resource directory of " + program + " lies outside the raw data of its section.");

			int at = (int)root;

			BitConverter.GetBytes((ushort)0).CopyTo(image, at + 12);
			BitConverter.GetBytes((ushort)1).CopyTo(image, at + 14);
			BitConverter.GetBytes(14u).CopyTo(image, at + 16);
			BitConverter.GetBytes(0x80000000u).CopyTo(image, at + 20);

			string path = Path.Combine(Path.GetTempPath(), "icon-loop-" + Guid.NewGuid().ToString("N") + ".exe");

			File.WriteAllBytes(path, image);

			return path;
		}

		throw new InvalidOperationException("The program has no resource section.");
	}

	[TestMethod]
	public void AProgramThatWasLockedIsReadAgainWhenItIsFreeAndItsWriteTimeIsTheSame()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		string path = Path.Combine(Path.GetTempPath(), "icon-retry-" + Guid.NewGuid().ToString("N") + ".exe");

		File.Copy(program, path);

		try
		{
			BitmapSource? expected = ExecutableIconConverter.LoadAsync(program, 32).GetAwaiter().GetResult();
			DateTime written = File.GetLastWriteTimeUtc(path);

			Assert.IsNotNull(expected, "The program has an icon.");

			using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
			{
				BitmapSource? whileHeld = ExecutableIconConverter.LoadAsync(path, 32).GetAwaiter().GetResult();

				Assert.IsTrue(whileHeld is null || whileHeld.IsFrozen);
				Assert.IsFalse(ExecutableIconConverter.TryGetCached(path, 32, out _), "A read that failed because the file is locked is not kept.");
			}

			Assert.AreEqual(written, File.GetLastWriteTimeUtc(path), "The file was not written.");

			BitmapSource? released = ExecutableIconConverter.LoadAsync(path, 32).GetAwaiter().GetResult();

			Assert.IsNotNull(released);
			CollectionAssert.AreEqual(Pixels(expected), Pixels(released), "The icon of the resource is read once the file is free.");
			Assert.IsTrue(ExecutableIconConverter.TryGetCached(path, 32, out _));
		}
		finally
		{
			File.Delete(path);
		}
	}

	private static byte[] Pixels(BitmapSource image)
	{
		int stride = (image.PixelWidth * image.Format.BitsPerPixel + 7) / 8;
		byte[] pixels = new byte[stride * image.PixelHeight];

		image.CopyPixels(pixels, stride, 0);

		return pixels;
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
