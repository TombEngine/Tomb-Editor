using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TombIDE.Core.Hosting;

/// <summary>
/// The command line of a second start of the IDE, as it is handed to the running one (plan step 4.1, single instance): the arguments, and the folder that the second process was
/// started in, which a relative path in the arguments is relative to.
/// </summary>
/// <param name="WorkingDirectory">The current folder of the second process.</param>
/// <param name="Arguments">The arguments of the second process.</param>
public sealed record ForwardedCommand(string WorkingDirectory, IReadOnlyList<string> Arguments)
{
	/// <summary>The largest message that the running IDE accepts, in bytes of text. A command line is far smaller; the limit keeps a stranger on the pipe from filling the memory.</summary>
	public const int MaxMessageLength = 64 * 1024;

	/// <summary>
	/// Makes the command of this process.
	/// </summary>
	/// <param name="arguments">The arguments of this process.</param>
	/// <returns>The command, with the current folder of this process.</returns>
	public static ForwardedCommand ForThisProcess(IReadOnlyList<string> arguments)
		=> new(Directory.GetCurrentDirectory(), arguments);

	/// <summary>
	/// Gets the files that the arguments name, as full paths: a relative path is relative to <see cref="WorkingDirectory"/>, the folder of the process that was started second (and
	/// not to the folder of the running IDE, which a double click on a file in a folder would not be in).
	/// </summary>
	/// <returns>The full paths, in the order of the command line; empty when the command line names no file (the second start only wants the window in front).</returns>
	public IReadOnlyList<string> ResolveFiles()
		=> [.. CommandLineOptions.Parse(Arguments).Files.Select(file => Path.GetFullPath(file, WorkingDirectory))];

	/// <summary>
	/// Writes the command as one line of text.
	/// </summary>
	/// <returns>The JSON text, without a line break.</returns>
	public string Serialize()
		=> JsonSerializer.Serialize(new Wire(1, WorkingDirectory, [.. Arguments]), ForwardedCommandJsonContext.Default.Wire);

	/// <summary>
	/// Reads a command that <see cref="Serialize"/> wrote.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The command, or <see langword="null"/> when the text is not one (a stranger on the pipe, a message of another version).</returns>
	public static ForwardedCommand? TryDeserialize(string text)
	{
		if (text.Length is 0 or > MaxMessageLength)
			return null;

		try
		{
			Wire? wire = JsonSerializer.Deserialize(text, ForwardedCommandJsonContext.Default.Wire);

			return wire is { Version: 1, WorkingDirectory: { Length: > 0 } directory, Arguments: { } arguments } && Path.IsPathRooted(directory)
				? new ForwardedCommand(directory, arguments)
				: null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	internal sealed record Wire(int Version, string WorkingDirectory, string[] Arguments);
}

[JsonSerializable(typeof(ForwardedCommand.Wire))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal sealed partial class ForwardedCommandJsonContext : JsonSerializerContext
{ }
