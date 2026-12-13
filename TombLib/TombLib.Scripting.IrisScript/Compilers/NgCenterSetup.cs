using System;
using System.IO;
using System.Linq;
using System.Text;

namespace TombLib.Scripting.IrisScript.Compilers;

/// <summary>
/// The set-up that NG Center needs before each build: its settings file, <c>TIDE\NGC\center_settings.bin</c>, holds the path of the virtual game engine (the folder it compiles in), and the
/// file that ships holds the path of the machine it was made on. The path is written at the two places where NG Center reads it, as the old TombIDE did at every start. NG Center cannot
/// read a path with a character outside ASCII, and its settings hold at most 255 characters of it, so such an install is refused with a message instead.
/// </summary>
internal static class NgCenterSetup
{
	/// <summary>The most characters that NG Center reads of the path of the virtual game engine.</summary>
	public const int MaxPathLength = 255;

	/// <summary>The offset of the first copy of the path in the settings file.</summary>
	public const int FirstPathOffset = 4;

	/// <summary>The size of the field of the first copy of the path, which the path is padded to with spaces.</summary>
	public const int FirstPathFieldLength = 2560;

	/// <summary>The offset of the second copy of the path in the settings file.</summary>
	public const int SecondPathOffset = 2820;

	/// <summary>The size of the field of the second copy of the path, which the path is padded to with spaces.</summary>
	public const int SecondPathFieldLength = 256;

	/// <summary>The file name of the settings of NG Center.</summary>
	public const string SettingsFileName = "center_settings.bin";

	/// <summary>
	/// Writes the path of the virtual game engine into the settings of NG Center, when it is not there already.
	/// </summary>
	/// <param name="paths">The folders of the NG Center that this install ships.</param>
	/// <exception cref="NgCenterSetupException">The install is in a folder that NG Center cannot work in (a character outside ASCII, or a path that is too long).</exception>
	/// <exception cref="IOException">The settings file cannot be written.</exception>
	/// <exception cref="UnauthorizedAccessException">The settings file may not be written.</exception>
	public static void Apply(IrisScriptCompilerPaths paths)
	{
		if (paths.ProgramDirectory.Any(static character => character > sbyte.MaxValue))
		{
			throw new NgCenterSetupException(
				"The folder that TombIDE runs from contains non-ASCII symbols, which NG Center cannot work with. " +
				"Remove all non-ASCII symbols from the path before building with NG Center: " + paths.ProgramDirectory);
		}

		string enginePath = paths.VGEDirectory;

		if (enginePath.Length > MaxPathLength)
		{
			throw new NgCenterSetupException(
				"The folder that TombIDE runs from is too long for NG Center. Shorten the path to at most " + (MaxPathLength - (enginePath.Length - paths.ProgramDirectory.Length)) +
				" characters before building with NG Center: " + paths.ProgramDirectory);
		}

		byte[] first = Pad(enginePath, FirstPathFieldLength);
		byte[] second = Pad(enginePath, SecondPathFieldLength);
		string file = Path.Combine(paths.InternalNGCDirectory, SettingsFileName);

		if (HoldsPath(file, first, second))
			return;

		using FileStream stream = new(file, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);

		stream.Position = FirstPathOffset;
		stream.Write(first, 0, first.Length);

		stream.Position = SecondPathOffset;
		stream.Write(second, 0, second.Length);
	}

	private static byte[] Pad(string path, int length)
	{
		byte[] bytes = new byte[length];

		Array.Fill(bytes, (byte)0x20);
		Encoding.ASCII.GetBytes(path, bytes);

		return bytes;
	}

	// The file is already right (an earlier build wrote it): it is not written again, so a build does not touch the file, or fail on a read-only one, for nothing.
	private static bool HoldsPath(string file, byte[] first, byte[] second)
	{
		if (!File.Exists(file))
			return false;

		try
		{
			using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

			return stream.Length >= SecondPathOffset + second.Length && Matches(stream, FirstPathOffset, first) && Matches(stream, SecondPathOffset, second);
		}
		catch (IOException)
		{
			return false;
		}
	}

	private static bool Matches(FileStream stream, int offset, byte[] expected)
	{
		byte[] actual = new byte[expected.Length];

		stream.Position = offset;
		stream.ReadExactly(actual);

		return actual.AsSpan().SequenceEqual(expected);
	}
}

/// <summary>
/// The install is in a folder that NG Center cannot work in.
/// </summary>
internal sealed class NgCenterSetupException : InvalidOperationException
{
	/// <summary>
	/// Initializes a new instance of the <see cref="NgCenterSetupException"/> class.
	/// </summary>
	/// <param name="message">What is wrong with the folder, and what to do.</param>
	public NgCenterSetupException(string message)
		: base(message)
	{ }
}
