using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Launching;

/// <summary>
/// Remembers the programs that TombIDE started as the game of a project, so that a game which the user started another way can be told from them.
/// </summary>
/// <remarks>
/// The launcher of a project starts the engine and may end at once. Windows keeps the id of the program that started another one, also when it ended, and it gives no later program the id of one that
/// is still held here. An earlier one can name the same id for a starter that ended long ago, so the times of the starts count too. An engine is not found when yet another program, which has ended, stood between the two. Every member can be used on any thread.
/// </remarks>
public sealed class GameRuns : IDisposable
{
	// A game has a launcher, an engine and hardly more; the number only ends a chain that goes in a circle.
	private const int MaxDepth = 16;
	private const int BasicInformation = 0;

	private readonly object _gate = new();
	private readonly Dictionary<string, Process> _programs = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Remembers the program that was started for a project. It takes the place of an earlier one, whose game is over when another one can start.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="program">The program; it is held until the next one, or until this object ends.</param>
	public void Add(Project project, Process program)
	{
		Process? earlier;

		lock (_gate)
		{
			string root = FolderPaths.Normalize(project.Root);

			_ = _programs.Remove(root, out earlier);
			_programs[root] = program;
		}

		earlier?.Dispose();
	}

	/// <summary>
	/// Tells whether a running program is the one that was started for a project, or was started by it.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="process">The program.</param>
	/// <returns><see langword="false"/> also for a program that Windows does not tell about, such as one with higher rights.</returns>
	public bool Contains(Project project, Process process)
	{
		lock (_gate)
			return _programs.TryGetValue(FolderPaths.Normalize(project.Root), out Process? started) && IsOrDescendsFrom(process, started);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		lock (_gate)
		{
			foreach (Process program in _programs.Values)
				program.Dispose();

			_programs.Clear();
		}
	}

	/// <summary>
	/// Tells whether a program is another one, or was started by it or by a program that it started.
	/// </summary>
	/// <param name="program">The program.</param>
	/// <param name="ancestor">The other one, whose id is still held.</param>
	/// <param name="find">Finds a program that runs by its id.</param>
	/// <returns><see langword="false"/> also when a program between the two has ended.</returns>
	internal static bool IsOrDescendsFrom(ProgramStart program, ProgramStart ancestor, Func<int, ProgramStart?> find)
	{
		if (program.Id == ancestor.Id)
			return true;

		for (int depth = 0; depth < MaxDepth && program.ParentId > 0; depth++)
		{
			ProgramStart? parent = program.ParentId == ancestor.Id ? ancestor : find(program.ParentId);

			// The id of a program that ended may belong to a later one, which cannot have started this one.
			if (parent is not { } starter || starter.Time > program.Time)
				return false;

			if (starter.Id == ancestor.Id)
				return true;

			program = starter;
		}

		return false;
	}

	private static bool IsOrDescendsFrom(Process process, Process ancestor)
	{
		try
		{
			return IsOrDescendsFrom(ReadStart(process), new ProgramStart(ancestor.Id, 0, ancestor.StartTime), FindStart);
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException or ArgumentException)
		{
			// A program ended meanwhile, or belongs to somebody else.
			return false;
		}
	}

	private static ProgramStart? FindStart(int id)
	{
		using var process = Process.GetProcessById(id);

		return ReadStart(process);
	}

	private static ProgramStart ReadStart(Process process)
		=> new(process.Id, GetParentId(process), process.StartTime);

	private static int GetParentId(Process process)
	{
		var information = default(ProcessInformation);
		int status = NtQueryInformationProcess(process.Handle, BasicInformation, ref information, Marshal.SizeOf<ProcessInformation>(), out _);

		return status == 0 ? (int)information.ParentId : 0;
	}

	[DllImport("ntdll.dll", ExactSpelling = true)]
	private static extern int NtQueryInformationProcess(IntPtr process, int informationClass, ref ProcessInformation information, int length, out int returnLength);

	/// <summary>
	/// A program as the search for its starter needs it.
	/// </summary>
	/// <param name="Id">The id of the program.</param>
	/// <param name="ParentId">The id that its starter had.</param>
	/// <param name="Time">When it started.</param>
	internal readonly record struct ProgramStart(int Id, int ParentId, DateTime Time);

	// PROCESS_BASIC_INFORMATION
	[StructLayout(LayoutKind.Sequential)]
	private struct ProcessInformation
	{
		public IntPtr ExitStatus;
		public IntPtr PebBaseAddress;
		public IntPtr AffinityMask;
		public IntPtr BasePriority;
		public IntPtr ProcessId;
		public IntPtr ParentId;
	}
}
