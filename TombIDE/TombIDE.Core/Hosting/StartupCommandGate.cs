using System;
using System.Collections.Generic;

namespace TombIDE.Core.Hosting;

/// <summary>
/// Holds the command lines that later starts of the IDE hand over until the shell can act on them (plan step 4.1, single instance): the hand-over is acknowledged as soon as the
/// owner received it, so a command that arrives while the window starts waits here, and is delivered in order when the window is on screen.
/// </summary>
/// <remarks>
/// The handler runs inside the gate, so that a command that arrives while the waiting ones are delivered cannot pass them; it must only post the work to the UI thread and return.
/// </remarks>
public sealed class StartupCommandGate
{
	private readonly object _lock = new();
	private readonly List<IReadOnlyList<string>> _waiting = [];
	private Action<IReadOnlyList<string>>? _handler;

	/// <summary>
	/// Takes a command line that a later start handed over. It runs on a pool thread.
	/// </summary>
	/// <param name="arguments">The full paths of the files that the later start was given, in the order of its command line.</param>
	public void Post(IReadOnlyList<string> arguments)
	{
		lock (_lock)
		{
			if (_handler is null)
				_waiting.Add(arguments);
			else
				_handler(arguments);
		}
	}

	/// <summary>
	/// Delivers the command lines that waited, and every one that arrives from now on, to the handler. Call it once, when the shell can act.
	/// </summary>
	/// <param name="handler">Acts on a command line; it posts the work to the UI thread and returns.</param>
	public void Open(Action<IReadOnlyList<string>> handler)
	{
		lock (_lock)
		{
			_handler = handler;

			foreach (IReadOnlyList<string> arguments in _waiting)
				handler(arguments);

			_waiting.Clear();
		}
	}
}
