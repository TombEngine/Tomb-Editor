using System;
using System.IO;
using System.Linq;
using System.Text;

namespace TombLib.Scripting.IrisScript.Compilers;

/// <summary>
/// The set-up that NG Center needs before each build: its settings file, <c>TIDE\NGC\center_settings.bin</c>, holds the path of the virtual game engine (the folder it compiles in), and the
/// file that ships holds the path of the machine it was made on. The path is written at the two places where NG Center reads it, as earlier TombIDE releases did at every start. NG Center cannot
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
	/// <exception cref="NgCenterSetupException">NG Center cannot work in this install: the folder has a character outside ASCII or is too long, the settings file is missing, or the folder cannot be written to.</exception>
	/// <exception cref="IOException">The settings file cannot be written.</exception>
	public static void Apply(IrisScriptCompilerPaths paths)
	{
		if (paths.ProgramDirectory.Any(static character => character > sbyte.MaxValue))
		{
			throw new NgCenterSetupException(
				NgCenterSetupProblem.NonAsciiPath,
				paths.ProgramDirectory,
				0,
				"The folder that TombIDE runs from contains non-ASCII symbols, which NG Center cannot work with. " +
				"Remove all non-ASCII symbols from the path before building with NG Center: " + paths.ProgramDirectory);
		}

		string enginePath = paths.VGEDirectory;

		if (enginePath.Length > MaxPathLength)
		{
			int limit = MaxPathLength - (enginePath.Length - paths.ProgramDirectory.Length);

			throw new NgCenterSetupException(
				NgCenterSetupProblem.PathTooLong,
				paths.ProgramDirectory,
				limit,
				"The folder that TombIDE runs from is too long for NG Center. Shorten the path to at most " + limit + " characters before building with NG Center: " + paths.ProgramDirectory);
		}

		string file = Path.Combine(paths.InternalNGCDirectory, SettingsFileName);

		// The file ships with TombIDE. A missing one is an install that lost it, not a file to make up: NG Center would not understand a stub.
		if (!File.Exists(file))
		{
			throw new NgCenterSetupException(
				NgCenterSetupProblem.SettingsMissing,
				file,
				0,
				"The settings file of NG Center is missing: " + file + ". Install TombIDE again.");
		}

		byte[] first = Pad(enginePath, FirstPathFieldLength);
		byte[] second = Pad(enginePath, SecondPathFieldLength);

		if (HoldsPath(file, first, second))
			return;

		try
		{
			using FileStream stream = new(file, FileMode.Open, FileAccess.Write, FileShare.Read);

			stream.Position = FirstPathOffset;
			stream.Write(first, 0, first.Length);

			stream.Position = SecondPathOffset;
			stream.Write(second, 0, second.Length);
		}
		catch (UnauthorizedAccessException exception)
		{
			throw new NgCenterSetupException(
				NgCenterSetupProblem.NotWritable,
				paths.InternalNGCDirectory,
				0,
				"TombIDE cannot write to " + paths.InternalNGCDirectory + ", where NG Center keeps its settings (an install under Program Files is read-only). Install TombIDE in a folder that you can write to.",
				exception);
		}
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
/// What keeps NG Center from working in this install.
/// </summary>
public enum NgCenterSetupProblem
{
	/// <summary>The folder that TombIDE runs from has a character outside ASCII.</summary>
	NonAsciiPath,

	/// <summary>The folder that TombIDE runs from is too long for the path that NG Center keeps in its settings.</summary>
	PathTooLong,

	/// <summary>The settings file of NG Center is not in the install.</summary>
	SettingsMissing,

	/// <summary>The folder of NG Center cannot be written to, which an install under Program Files is.</summary>
	NotWritable
}

/// <summary>
/// The install cannot be used by NG Center. The message is English; a host that has its own texts builds its sentence from <see cref="Problem"/>, <see cref="Detail"/> and <see cref="Limit"/>.
/// </summary>
public sealed class NgCenterSetupException : InvalidOperationException
{
	/// <summary>
	/// Initializes a new instance of the <see cref="NgCenterSetupException"/> class.
	/// </summary>
	/// <param name="problem">What is wrong.</param>
	/// <param name="detail">The folder or file that it is about.</param>
	/// <param name="limit">The most characters that the path may have, for <see cref="NgCenterSetupProblem.PathTooLong"/>; otherwise 0.</param>
	/// <param name="message">The English sentence.</param>
	/// <param name="innerException">The error that caused it, or <see langword="null"/>.</param>
	public NgCenterSetupException(NgCenterSetupProblem problem, string detail, int limit, string message, Exception? innerException = null)
		: base(message, innerException)
	{
		Problem = problem;
		Detail = detail;
		Limit = limit;
	}

	/// <summary>Gets what is wrong.</summary>
	public NgCenterSetupProblem Problem { get; }

	/// <summary>Gets the folder or file that the problem is about.</summary>
	public string Detail { get; }

	/// <summary>Gets the most characters that the path may have, for <see cref="NgCenterSetupProblem.PathTooLong"/>; otherwise 0.</summary>
	public int Limit { get; }
}
