using CommunityToolkit.Mvvm.ComponentModel;
using System;
using TombIDE.Presentation.Localization;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The region of the status bar (step 4.3): the message of the last thing that the shell did, and the engine item of the project in front.
/// </summary>
public sealed class StatusBarViewModel : ObservableObject, IShellStatus
{
	private readonly ILocalizer _text;

	private ShellViewModel? _shell;
	private string? _message;

	/// <summary>
	/// Creates the region.
	/// </summary>
	/// <param name="text">The texts.</param>
	public StatusBarViewModel(ILocalizer text)
		=> _text = text;

	/// <summary>Gets the message at the left of the bar: what the shell reported last, or "Ready".</summary>
	public string Message => _message ?? _text["Shell.StatusBar.Ready"];

	/// <inheritdoc/>
	public void Report(string message)
	{
		_message = message;

		OnPropertyChanged(nameof(Message));
	}

	/// <summary>
	/// Connects the region to the shell that it shows.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
		=> _shell = shell ?? throw new ArgumentNullException(nameof(shell));
}
