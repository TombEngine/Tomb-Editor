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
/// The launcher of a project starts the engine and may end at once. Windows keeps the id of the program that started another one, also when it ended, and it gives no other program the id of one that is
/// still held here, so the engine can be told by it. An engine is not found when
/// yet another program that has ended stood between the two. Every member can be used on any thread.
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
			return _programs.TryGetValue(FolderPaths.Normalize(project.Root), out Process? started) && IsOrDescendsFrom(process, started.Id);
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

	private static bool IsOrDescendsFrom(Process process, int ancestorId)
	{
		if (process.Id == ancestorId)
			return true;

		try
		{
			int parentId = GetParentId(process);

			if (parentId == ancestorId)
				return true;

			DateTime start = process.StartTime;

			for (int depth = 0; depth < MaxDepth && parentId > 0; depth++)
			{
				using var parent = Process.GetProcessById(parentId);

				// The id of a program that ended may belong to a later one, which cannot have started this one.
				if (parent.StartTime > start)
					return false;

				start = parent.StartTime;
				parentId = GetParentId(parent);

				if (parentId == ancestorId)
					return true;
			}
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException or ArgumentException)
		{
			// The program ended meanwhile, or belongs to somebody else.
		}

		return false;
	}

	private static int GetParentId(Process process)
	{
		var information = default(ProcessInformation);
		int status = NtQueryInformationProcess(process.Handle, BasicInformation, ref information, Marshal.SizeOf<ProcessInformation>(), out _);

		return status == 0 ? (int)information.ParentId : 0;
	}

	[DllImport("ntdll.dll", ExactSpelling = true)]
	private static extern int NtQueryInformationProcess(IntPtr process, int informationClass, ref ProcessInformation information, int length, out int returnLength);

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
