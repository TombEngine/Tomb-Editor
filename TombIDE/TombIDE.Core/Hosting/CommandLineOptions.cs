using System;
using System.Collections.Generic;
using System.Globalization;

namespace TombIDE.Core.Hosting;

/// <summary>
/// What the command line of TombIDE says: the project files to open (a double click on a <c>.trproj</c> file passes one), the folder of the
/// configuration, the agent relay, and the wait for the process that a relaunch replaces.
/// </summary>
/// <remarks>
/// <para>
/// The parser never throws: an argument that it does not know is a file name, and the shell decides what to do with it (a file that is not a project file is refused with a
/// message, as the old IDE did). A switch is accepted in the forms <c>--name value</c> and <c>--name=value</c>, in any order and with any case.
/// </para>
/// <para>
/// This class is free of UI types, and so is everything that the start of the process runs before the check for the agent relay: the runtime loads the types that a method names when
/// it compiles the method, so a UI type here would load the UI libraries before the relay connects.
/// </para>
/// </remarks>
public sealed class CommandLineOptions
{
	/// <summary>
	/// The switch that starts the agent relay: the executable connects its standard input and output to the bridge of the running IDE and creates no window. The entry point checks for it
	/// before this parser runs, with <c>AgentBridgeRelay.IsRequested</c> of the Workbench, which Core cannot reference; the parser knows it so that it is never taken for a file, and a test
	/// of the app keeps the two spellings equal.
	/// </summary>
	public const string AgentRelaySwitch = "--mcp-relay";

	/// <summary>The switch that names the folder of the configuration, which holds the list of projects of the IDE.</summary>
	public const string ConfigDirectorySwitch = "--config-dir";

	/// <summary>The switch that tells a new process to wait until the process with the given id exited; it is followed by that id, and by the start time of that process after an <c>@</c>.</summary>
	public const string WaitForExitSwitch = "--wait-for-exit";

	/// <summary>
	/// The switch that starts the IDE without its extensions, for one that keeps it from starting. The shared start of the extensions has the switch too, which Core cannot reference; a test of the app
	/// keeps the two spellings equal.
	/// </summary>
	public const string NoExtensionsSwitch = "--no-extensions";

	/// <summary>
	/// The switch that names the folder of an extension that runs in this start alone, for its author; it can stand there several times. The shared start of the extensions has the switch too, and a test of the app
	/// keeps the two spellings equal.
	/// </summary>
	public const string ExtensionSwitch = "--extension";

	private const char StartSeparator = '@';

	/// <summary>Gets a value indicating whether the agent relay is asked for.</summary>
	public bool IsAgentRelay { get; private init; }

	/// <summary>Gets the folder of the configuration that the command line names, or <see langword="null"/>.</summary>
	public string? ConfigDirectory { get; private init; }

	/// <summary>Gets the process that a relaunch waits for, or <see langword="null"/> for a normal start.</summary>
	public ProcessToWaitFor? WaitFor { get; private init; }

	/// <summary>Gets a value indicating whether this start leaves the extensions out. They stay turned on for the next one, also after a relaunch.</summary>
	public bool NoExtensions { get; private init; }

	/// <summary>Gets the folders of the extensions for this start, as the command line writes them. A relaunch does not hand them on.</summary>
	public IReadOnlyList<string> Extensions { get; private init; } = [];

	/// <summary>Gets the file names, in the order of the command line; the first is the project that the IDE opens.</summary>
	public IReadOnlyList<string> Files { get; private init; } = [];

	/// <summary>
	/// Reads a command line.
	/// </summary>
	/// <param name="args">The arguments of the process.</param>
	/// <returns>What they say.</returns>
	public static CommandLineOptions Parse(IReadOnlyList<string> args)
	{
		bool relay = false;
		bool noExtensions = false;
		string? config = null;
		ProcessToWaitFor? waitFor = null;
		var files = new List<string>();
		var extensions = new List<string>();

		for (int index = 0; index < args.Count; index++)
		{
			string argument = args[index];

			if (string.Equals(argument, AgentRelaySwitch, StringComparison.OrdinalIgnoreCase))
				relay = true;
			else if (string.Equals(argument, NoExtensionsSwitch, StringComparison.OrdinalIgnoreCase))
				noExtensions = true;
			else if (TryReadValue(args, ref index, ConfigDirectorySwitch, out string? configValue))
				config = configValue;
			else if (TryReadValue(args, ref index, WaitForExitSwitch, out string? waitValue))
				waitFor = ParseProcess(waitValue) ?? waitFor;
			else if (TryReadValue(args, ref index, ExtensionSwitch, out string? extension))
				extensions.Add(extension ?? string.Empty);
			else
				files.Add(argument);
		}

		return new CommandLineOptions { IsAgentRelay = relay, ConfigDirectory = config, WaitFor = waitFor, NoExtensions = noExtensions, Extensions = extensions, Files = files };
	}

	/// <summary>
	/// Writes the argument that names the process to wait for, for the command line of a relaunch.
	/// </summary>
	/// <param name="processId">The id of the process that is ending.</param>
	/// <param name="processStartUtc">The time that process started, or <see langword="null"/> to wait for whatever process has the id.</param>
	/// <returns>The value that follows <see cref="WaitForExitSwitch"/>.</returns>
	public static string FormatWaitValue(int processId, DateTime? processStartUtc)
		=> processStartUtc is { } started
			? string.Concat(processId.ToString(CultureInfo.InvariantCulture), StartSeparator, started.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture))
			: processId.ToString(CultureInfo.InvariantCulture);

	private static bool TryReadValue(IReadOnlyList<string> args, ref int index, string name, out string? value)
	{
		string argument = args[index];

		value = null;

		if (string.Equals(argument, name, StringComparison.OrdinalIgnoreCase))
		{
			if (index + 1 >= args.Count)
				return true;

			value = args[++index];

			return true;
		}

		if (argument.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
		{
			value = argument[(name.Length + 1)..];

			return true;
		}

		return false;
	}

	private static ProcessToWaitFor? ParseProcess(string? value)
	{
		if (value is null)
			return null;

		string[] parts = value.Split(StartSeparator, 2);

		if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int processId))
			return null;

		DateTime? startUtc = parts.Length == 2 && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks) && ticks is > 0 && ticks <= DateTime.MaxValue.Ticks
			? new DateTime(ticks, DateTimeKind.Utc)
			: null;

		return new ProcessToWaitFor(processId, startUtc);
	}
}

/// <summary>
/// The process that a relaunched IDE waits for before it opens anything.
/// </summary>
/// <param name="ProcessId">The id of the process.</param>
/// <param name="StartUtc">When the process started, so that a process that got the same id later is not waited for; <see langword="null"/> to wait for whatever has the id.</param>
public sealed record ProcessToWaitFor(int ProcessId, DateTime? StartUtc);
