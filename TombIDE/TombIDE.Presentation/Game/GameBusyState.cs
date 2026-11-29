using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace TombIDE.Presentation.Game;

/// <summary>
/// Whether the Game page is writing something: a picture, the icon, the launcher, <c>splash.xml</c> or a folder of the project. The page cannot be left while it does (the project stays
/// open until the write ends, as it does for the pages of the Level Manager that work), and the commands that change the project wait for it, so that two writes never overlap on the page.
/// </summary>
public sealed class GameBusyState : ObservableObject
{
	private int _count;

	/// <summary>Gets a value indicating whether a write of the page runs.</summary>
	public bool IsBusy => _count > 0;

	/// <summary>Gets a value indicating whether no write of the page runs, so a command that changes the project can run.</summary>
	public bool IsIdle => _count == 0;

	/// <summary>Raised after <see cref="IsBusy"/> changed, for the commands to look again.</summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Starts a write. The page is busy until the returned scope is disposed.
	/// </summary>
	/// <returns>The scope of the write.</returns>
	public IDisposable Begin()
	{
		_count++;

		if (_count == 1)
			Raise();

		return new Scope(this);
	}

	private void End()
	{
		_count--;

		if (_count == 0)
			Raise();
	}

	private void Raise()
	{
		OnPropertyChanged(nameof(IsBusy));
		OnPropertyChanged(nameof(IsIdle));
		Changed?.Invoke(this, EventArgs.Empty);
	}

	private sealed class Scope(GameBusyState owner) : IDisposable
	{
		private bool _isDisposed;

		public void Dispose()
		{
			if (_isDisposed)
				return;

			_isDisposed = true;
			owner.End();
		}
	}
}
