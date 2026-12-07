using System;
using System.Threading.Tasks;
using System.Windows;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The per-project state of the studio's service scope: the project source of the host, the way back to the host, and the owner
/// window of the dialogs.
/// </summary>
/// <remarks>
/// The composition root creates one DI scope per opened project (plan 2.5, T40) and the host factory initializes this object first, so
/// every scoped service can take the project source from the container. It is the only place that holds the source.
/// </remarks>
internal sealed class ProjectScope
{
	private readonly StudioShellHosting _hosting;

	private IScriptingStudioProjectSource? _source;
	private IntPtr _registeredOwner;

	/// <summary>
	/// Initializes a new instance of the <see cref="ProjectScope"/> class.
	/// </summary>
	/// <param name="hosting">How the host shows the studios, or <see langword="null"/> for a studio that stands alone.</param>
	public ProjectScope(StudioShellHosting? hosting = null)
		=> _hosting = hosting ?? StudioShellHosting.Standalone;

	/// <summary>
	/// Gets a value indicating whether a shell hosts the studio and gives it its quick pick and its history. It is the one answer to the question: the window, the commands and the keys of the studio read it,
	/// and <see cref="ShellLink"/> can only be set while it is <see langword="true"/>.
	/// </summary>
	public bool IsShellHosted => _hosting.IsShellHosted;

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
	/// <exception cref="InvalidOperationException">The scope was initialized before.</exception>
	public void Initialize(IScriptingStudioProjectSource source)
	{
		ArgumentNullException.ThrowIfNull(source);

		if (_source is not null)
			throw new InvalidOperationException("The project scope was initialized before.");

		_source = source;
	}

	/// <summary>
	/// Gets the link to the quick pick and the navigation history of the host (<see cref="IScriptingStudioHost.AttachShell"/>), or <see langword="null"/> for a studio that stands alone.
	/// </summary>
	public IScriptingStudioShellLink? ShellLink { get; private set; }

	/// <summary>
	/// Sets the link to the host. Called by the host before the studio starts.
	/// </summary>
	/// <param name="link">The link.</param>
	/// <exception cref="InvalidOperationException">The studio is not shell hosted.</exception>
	public void AttachShell(IScriptingStudioShellLink link)
	{
		if (!IsShellHosted)
			throw new InvalidOperationException("A studio that stands alone has no shell to link to; the host registers StudioShellHosting.Shell for the studios that a shell hosts.");

		ShellLink = link;
	}

	/// <summary>
	/// Gets the task of the startup of the studio, or a completed task while the studio has not started. The startup steps handle their own failures, so it never faults.
	/// </summary>
	public Task Startup { get; private set; } = Task.CompletedTask;

	/// <summary>
	/// Records the startup of the studio, which the requests wait for.
	/// </summary>
	/// <param name="startup">The task of the startup steps.</param>
	public void SetStartup(Task startup)
		=> Startup = startup;

	/// <summary>
	/// Records the handle of the hosting window.
	/// </summary>
	/// <param name="ownerHandle">The handle of the hosting form or window.</param>
	/// <param name="registerAsDialogOwner">
	/// Whether the handle becomes the owner of every dialog that no WPF window owns (the WinForms host: the message boxes, the input boxes and the Options window then stay above the
	/// form). A WPF host registers its window itself, once, because several studios share it and the first to stop must not take it away from the others.
	/// </param>
	public void SetOwner(IntPtr ownerHandle, bool registerAsDialogOwner = true)
	{
		OwnerHandle = ownerHandle;

		if (!registerAsDialogOwner)
			return;

		_registeredOwner = ownerHandle;

		DialogOwner.Register(ownerHandle);
	}

	/// <summary>
	/// Forgets the owner: the handle that this scope recorded, and the dialog owner that it registered (never one that the host registered).
	/// </summary>
	public void ClearOwner()
	{
		if (_registeredOwner != IntPtr.Zero)
			DialogOwner.Unregister(_registeredOwner);

		_registeredOwner = IntPtr.Zero;
		OwnerHandle = IntPtr.Zero;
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
