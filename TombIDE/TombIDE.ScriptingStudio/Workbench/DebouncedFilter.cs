using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using System;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// Applies the text of a filter box once the user stopped typing, as VS Code does (phase 10 part A review 10): a filter over thousands of rows takes 0.4 to 0.5 s, so filtering on every
/// key stalls the window once for each key. Clearing the box applies at once and drops what was waiting, because showing every row again is what the user asked for.
/// </summary>
internal sealed class DebouncedFilter
{
	/// <summary>
	/// The time without a key after which a filter is applied.
	/// </summary>
	public static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(200);

	private readonly Action<string> _apply;
	private readonly DispatcherDebouncer _debouncer;

	private string _pending = string.Empty;

	/// <summary>
	/// Initializes a new instance of the <see cref="DebouncedFilter"/> class on the dispatcher of the calling thread.
	/// </summary>
	/// <param name="apply">Applies a filter text; an empty text clears the filter.</param>
	/// <param name="delay">The time without a key after which a text is applied, or <see langword="null"/> for <see cref="DefaultDelay"/>.</param>
	public DebouncedFilter(Action<string> apply, TimeSpan? delay = null)
	{
		_apply = apply;
		_debouncer = new DispatcherDebouncer(delay ?? DefaultDelay, UiDispatcher.FromCurrent());
	}

	/// <summary>
	/// Takes the text that the box holds now.
	/// </summary>
	/// <param name="text">The text.</param>
	public void Change(string text)
	{
		_pending = text;

		if (text.Length == 0)
		{
			_debouncer.Cancel();
			_apply(text);

			return;
		}

		// A key restarts the wait.
		_debouncer.Arm(ApplyPending);
	}

	private void ApplyPending()
		=> _apply(_pending);
}
