using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The region of the sidebar (step 4.3): the modes of the front session, the sidebar shortcuts and the FLEP button.
/// </summary>
public sealed class SidebarViewModel : ObservableObject
{
	private ShellViewModel? _shell;

	/// <summary>
	/// Connects the region to the shell that it shows.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
		=> _shell = shell ?? throw new ArgumentNullException(nameof(shell));
}
