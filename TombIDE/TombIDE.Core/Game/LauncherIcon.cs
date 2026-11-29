using Nickelony.Toolkit.NativeIcons;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombIDE.Core.Game;

/// <summary>
/// The sizes of the images of the icon of a launcher (plan step 8.2c, decision Q2): the images that Windows reads from an icon are 16, 32, 48 and 256 pixels, and 24 pixels at some scales of
/// the screen. The launcher of TombIDE keeps exactly the first four, so they are the ones that the page checks.
/// </summary>
public static class LauncherIconSizes
{
	/// <summary>The sizes that the icon needs, the largest first.</summary>
	public static readonly IReadOnlyList<int> Required = [256, 48, 32, 16];

	/// <summary>The size that an icon may have besides the required ones, for screens at some scales.</summary>
	public const int Optional = 24;

	/// <summary>The size of the largest image, which a smaller image is made from and which cannot be made from a smaller one.</summary>
	public const int Largest = 256;

	/// <summary>
	/// The size at which the Large icons view of Explorer draws the icon of a program, such as the launcher, at 100 % display scaling. Measured on Windows 11 (2026-11-29, a window that was started for
	/// the purpose and a PrintWindow of it): the icon of an executable with a solid 256 px image covers 96 x 96 px, the whole cell (an .ico file itself is drawn 90 x 90 px inside the same cell, with a margin).
	/// Extra large icons cover 244 px and Medium icons 45 px of an .ico file.
	/// </summary>
	public const int LargeIconsView = 96;
}

/// <summary>
/// An image of the icon of a launcher, with its pixels.
/// </summary>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="BitsPerPixel">The depth that the resource states.</param>
/// <param name="Pixels">The pixels, or <see langword="null"/> for an image that cannot be read.</param>
public sealed record LauncherIconImage(int Width, int Height, int BitsPerPixel, RasterImage? Pixels)
{
	/// <summary>Whether the image is square.</summary>
	public bool IsSquare => Width == Height;
}

/// <summary>
/// A size that the icon of a launcher needs and lacks.
/// </summary>
/// <param name="Size">The edge of the missing image in pixels.</param>
/// <param name="CanFix">Whether the page can make it: from an image that is larger. The largest size cannot be made from a smaller image, so it has only its reason.</param>
public sealed record LauncherIconProblem(int Size, bool CanFix);

/// <summary>
/// What the page can tell about the icon of the launcher of a project.
/// </summary>
public enum LauncherIconStatus
{
	/// <summary>The launcher has an icon, which the other members describe.</summary>
	Ready,

	/// <summary>The project has no launcher (the legacy project structure), so it has no icon to show or change.</summary>
	NoLauncher,

	/// <summary>The launcher is there and has no icon.</summary>
	NoIcon,

	/// <summary>The launcher is not a program that can be read (it is damaged, or in use and not readable).</summary>
	Unreadable
}

/// <summary>
/// The icon of the launcher of a project as it is.
/// </summary>
/// <param name="Status">What can be told.</param>
/// <param name="LauncherFile">The full path of the launcher, or <see langword="null"/> when the project has none.</param>
/// <param name="Images">The images of the icon, the largest first.</param>
/// <param name="Problems">The sizes that the icon needs and lacks.</param>
/// <param name="IsDefault">Whether the images are the ones of the default icon of the engine, so that Reset to Default has nothing to do.</param>
/// <param name="IsSigned">Whether the launcher carries a signature: it cannot take another icon, which would break the signature.</param>
public sealed record LauncherIconState(LauncherIconStatus Status, string? LauncherFile, IReadOnlyList<LauncherIconImage> Images, IReadOnlyList<LauncherIconProblem> Problems, bool IsDefault, bool IsSigned)
{
	/// <summary>The state of a project that has no launcher.</summary>
	public static readonly LauncherIconState None = new(LauncherIconStatus.NoLauncher, null, [], [], false, false);

	/// <summary>Whether the page offers to change the icon.</summary>
	public bool CanChange => Status is LauncherIconStatus.Ready or LauncherIconStatus.NoIcon && !IsSigned;

	/// <summary>Whether the icon has the optional image of 24 pixels.</summary>
	public bool HasOptionalImage => Images.Any(static image => image.IsSquare && image.Width == LauncherIconSizes.Optional);
}

/// <summary>
/// Why the icon of a launcher was not changed.
/// </summary>
public enum LauncherIconFailure
{
	/// <summary>The project has no launcher.</summary>
	NoLauncher,

	/// <summary>The launcher carries a signature, which a new icon would break; the launcher is as it was.</summary>
	Signed,

	/// <summary>The picture has problems that were not fixed, or is not an icon.</summary>
	NotReady,

	/// <summary>The default icon of the engine is not in the templates of the IDE.</summary>
	DefaultMissing,

	/// <summary>The launcher is not a program that can be read.</summary>
	Unreadable,

	/// <summary>The launcher cannot be written: it is running, or read-only.</summary>
	WriteFailed,

	/// <summary>The launcher is not the file that the change wrote (an engine update replaced it): the undo would bring back the program as it was before, an old version of the launcher, so it is not made.</summary>
	ChangedSince
}

/// <summary>
/// The icon of a launcher was not changed. The launcher is as it was.
/// </summary>
public sealed class LauncherIconException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="failure">Why the icon was not changed.</param>
	/// <param name="message">The message.</param>
	/// <param name="innerException">The error that ended the change, if there was one.</param>
	public LauncherIconException(LauncherIconFailure failure, string message, Exception? innerException = null)
		: base(message, innerException)
		=> Failure = failure;

	/// <summary>Why the icon was not changed.</summary>
	public LauncherIconFailure Failure { get; }
}

/// <summary>
/// Facts about the file of a program that the icon service needs.
/// </summary>
internal static class ProgramFiles
{
	/// <summary>
	/// Tells whether a Windows program carries a signature: the security directory of its header points at a certificate table.
	/// </summary>
	/// <param name="program">The content of the program.</param>
	/// <returns><see langword="true"/> when it is signed.</returns>
	public static bool IsSigned(ReadOnlySpan<byte> program)
	{
		if (program.Length < 0x40)
			return false;

		int header = BinaryPrimitives.ReadInt32LittleEndian(program[0x3C..]);

		if (header < 0 || header + 24 + 2 > program.Length)
			return false;

		int optional = header + 24;
		int directories = optional + (BinaryPrimitives.ReadUInt16LittleEndian(program[optional..]) == 0x20B ? 112 : 96);

		// The fifth entry of the data directory is the certificate table: its offset in the file, and its size.
		int security = directories + 4 * 8;

		if (security + 8 > program.Length)
			return false;

		return BinaryPrimitives.ReadInt32LittleEndian(program[security..]) != 0 && BinaryPrimitives.ReadInt32LittleEndian(program[(security + 4)..]) != 0;
	}
}
