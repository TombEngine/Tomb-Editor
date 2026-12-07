using Nickelony.Toolkit.SingleInstance;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace TombIDE.Core.Hosting;

/// <summary>
/// The single instance of the IDE on a configuration folder (plan step 4.1), over <see cref="SingleInstanceGate"/> of the Toolkit: the first start owns the name of the folder and a later
/// start hands the files of its command line over (as full paths, resolved in the folder of the later start) and ends without a window.
/// </summary>
/// <remarks>
/// The name stands for the configuration folder (<see cref="NameFor"/>), not for the program: an IDE that was started with another folder (a test, or a second set of projects) is
/// another instance and runs beside this one.
/// </remarks>
public static class IdeInstance
{
	private const int Attempts = 3;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Makes the name that stands for a configuration folder.
	/// </summary>
	/// <param name="configDirectory">The configuration folder.</param>
	/// <returns>A name that is the same for the same folder (without regard to case and to a trailing separator) and different for another one; it follows the rules of the names of the Toolkit pipes.</returns>
	public static string NameFor(string configDirectory)
	{
		string normalized = FolderPaths.Normalize(configDirectory).ToUpperInvariant();
		byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));

		return "tombide-" + Convert.ToHexString(hash, 0, 8);
	}

	/// <summary>
	/// Makes what a later start hands over: the files of its command line as full paths. The running IDE needs no switch, and a relative path would be relative to the folder of the running IDE.
	/// </summary>
	/// <param name="args">The arguments of this process.</param>
	/// <returns>
	/// The full paths, in the order of the command line, within the bounds of one hand-over (<see cref="SingleInstanceGate.MaxArguments"/> files, each of at most <see cref="SingleInstanceGate.MaxArgumentBytes"/> bytes in UTF-8; a file
	/// beyond them stays behind and is logged); empty when the command line names no file (the later start only wants the window in front).
	/// </returns>
	public static IReadOnlyList<string> HandOverArguments(IReadOnlyList<string> args)
	{
		List<string> handOver = [];

		foreach (string path in CommandLineOptions.Parse(args).Files.Select(ToFullPath))
		{
			if (Encoding.UTF8.GetByteCount(path) > SingleInstanceGate.MaxArgumentBytes)
			{
				s_logger.Warn("The file {0} is not handed over to the running IDE: its path is longer than {1} bytes.", path, SingleInstanceGate.MaxArgumentBytes);

				continue;
			}

			if (handOver.Count == SingleInstanceGate.MaxArguments)
			{
				s_logger.Warn("Only the first {0} files of the command line are handed over to the running IDE.", SingleInstanceGate.MaxArguments);

				break;
			}

			handOver.Add(path);
		}

		return handOver;
	}

	/// <summary>
	/// Becomes the instance that owns the name, or hands the command line to the one that owns it.
	/// </summary>
	/// <param name="name">The name (<see cref="NameFor"/>).</param>
	/// <param name="args">The arguments of this process.</param>
	/// <param name="commands">Takes the command lines that later starts hand over, once this process owns the name.</param>
	/// <param name="gate">The gate to dispose when the process ends, when this process owns the name; otherwise, <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token that cancels the hand-over.</param>
	/// <returns>How the start ended.</returns>
	public static InstanceStart Start(string name, IReadOnlyList<string> args, StartupCommandGate commands, out SingleInstanceGate? gate, CancellationToken cancellationToken = default)
	{
		IReadOnlyList<string> handOver = HandOverArguments(args);

		for (int attempt = 1; attempt <= Attempts; attempt++)
		{
			SingleInstanceAcquireResult result = SingleInstanceGate.Acquire(name, new SingleInstanceGateOptions { HandleArguments = commands.Post, ReportFault = ReportFault });

			gate = result.Gate;

			if (result.Outcome == SingleInstanceAcquireOutcome.Owner)
				return InstanceStart.Owner;

			if (result.Outcome == SingleInstanceAcquireOutcome.Unavailable)
			{
				// The user has no folder that the lock can live in. The project lock still keeps two IDEs from one project, so the IDE runs without the single instance.
				s_logger.Warn(result.Exception, "The single instance check is not available; this IDE runs without it.");

				return InstanceStart.Unguarded;
			}

			SingleInstanceSendOutcome outcome = SingleInstanceGate.SendAsync(name, handOver, cancellationToken).GetAwaiter().GetResult();

			if (outcome == SingleInstanceSendOutcome.Delivered)
				return InstanceStart.HandedOver;

			// An owner that is gone since the lock was probed leaves the name free: ask for it again. Any other outcome is a process that does not answer.
			if (outcome != SingleInstanceSendOutcome.Unavailable)
				break;
		}

		gate = null;

		return InstanceStart.NoAnswer;
	}

	private static void ReportFault(Exception exception)
		=> s_logger.Warn(exception, "A command line of a second start was not handled.");

	private static string ToFullPath(string file)
	{
		try
		{
			return Path.GetFullPath(file);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return file;
		}
	}
}

/// <summary>
/// How the start of the IDE ended with regard to the single instance.
/// </summary>
public enum InstanceStart
{
	/// <summary>This process owns the name: it runs the IDE and takes the command lines of later starts.</summary>
	Owner,

	/// <summary>The user has no folder for the lock: this process runs the IDE without the check.</summary>
	Unguarded,

	/// <summary>Another IDE owns the name and took the command line: this process ends without a window.</summary>
	HandedOver,

	/// <summary>Another process holds the name and does not answer.</summary>
	NoAnswer
}
