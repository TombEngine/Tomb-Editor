using System;
using System.Windows;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The per-project state of the studio's service scope: the project source of the host, the way back to the host, and the owner
/// window of the dialogs.
/// </summary>
/// <remarks>
/// The composition root creates one DI scope per opened project (plan 2.5, T40) and the host factory initialises this object first, so
/// every scoped service can take the project source from the container. It is the only place that holds the source.
/// </remarks>
internal sealed class ProjectScope
{
	private IScriptingStudioProjectSource? _source;

	/// <summary>
	/// Raised when a part of the studio asks the host to close TombIDE.
	/// </summary>
	public event EventHandler? ExitRequested;

	/// <summary>
	/// Raised when a request changed a file in the background.
	/// </summary>
	public event EventHandler? ExternalContentChanged;

	/// <summary>
	/// Raised when the main window of the host gains or loses the foreground.
	/// </summary>
	public event EventHandler<bool>? MainWindowFocusChanged;

	/// <summary>
	/// Raised when the studio's tab of the host became active.
	/// </summary>
	public event EventHandler? HostTabActivated;

	/// <summary>
	/// Raised when the content of the studio changed: the workbench window replaces the placeholder once it is built.
	/// </summary>
	public event EventHandler? ContentChanged;

	/// <summary>
	/// Gets the content that the host shows, or <see langword="null"/> while the studio has none and the host shows its placeholder.
	/// </summary>
	public UIElement? Content { get; private set; }

	/// <summary>
	/// Gets the handle of the hosting form, which owns every dialog of the studio, or <see cref="IntPtr.Zero"/> before the studio is mounted.
	/// </summary>
	public IntPtr OwnerHandle { get; private set; }

	/// <summary>
	/// Gets the project source of the host.
	/// </summary>
	/// <exception cref="InvalidOperationException"><see cref="Initialize"/> was not called.</exception>
	public IScriptingStudioProjectSource Source
		=> _source ?? throw new InvalidOperationException("The project scope has not been initialized.");

	/// <summary>
	/// Sets the project source. Called once by the host factory.
	/// </summary>
	/// <param name="source">The project source.</param>
	/// <exception cref="InvalidOperationException">The scope was initialised before.</exception>
	public void Initialize(IScriptingStudioProjectSource source)
	{
		ArgumentNullException.ThrowIfNull(source);

		if (_source is not null)
			throw new InvalidOperationException("The project scope was initialized before.");

		_source = source;
	}

	/// <summary>
	/// Records the handle of the hosting form.
	/// </summary>
	/// <param name="ownerHandle">The handle of the hosting form.</param>
	public void SetOwner(IntPtr ownerHandle)
	{
		OwnerHandle = ownerHandle;

		// Every dialog that no WPF window owns (the message boxes, the input boxes, the Options window) is owned by the form, so it stays above it.
		DialogOwner.Register(ownerHandle);
	}

	/// <summary>
	/// Sets the content that the host shows. The host disposes it when it stops.
	/// </summary>
	/// <param name="content">The content.</param>
	public void SetContent(UIElement content)
	{
		ArgumentNullException.ThrowIfNull(content);

		Content = content;
		ContentChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Asks the host to close TombIDE.
	/// </summary>
	public void RequestExit()
		=> ExitRequested?.Invoke(this, EventArgs.Empty);

	/// <summary>
	/// Tells the host that a request changed a file in the background.
	/// </summary>
	public void IndicateExternalChange()
		=> ExternalContentChanged?.Invoke(this, EventArgs.Empty);

	/// <summary>
	/// Forwards a focus change of the main window.
	/// </summary>
	/// <param name="isFocused">Whether the main window is in the foreground.</param>
	public void NotifyMainWindowFocusChanged(bool isFocused)
		=> MainWindowFocusChanged?.Invoke(this, isFocused);

	/// <summary>
	/// Forwards the activation of the studio's tab.
	/// </summary>
	public void NotifyHostTabActivated()
		=> HostTabActivated?.Invoke(this, EventArgs.Empty);
}
