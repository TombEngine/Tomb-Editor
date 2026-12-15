using NLog;
using System;
using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// The mount point of the studio of one session (plan steps 4.8 and 8.1): the studio starts once the files that it needs are ready, and it is shown whenever the view of the session offers
/// a container for it. A session that is closing starts and mounts nothing.
/// </summary>
/// <remarks>
/// <para>
/// The two are separate on purpose. The studio runs as soon as its files are ready, so that it has restored its documents and answers the requests of the pages when the user comes to the
/// Script mode, and so that a session in the background keeps working. The view of the Script mode is built again each time the mode is shown and goes away when another mode or another
/// session is shown, so <see cref="AttachContainer"/> and <see cref="DetachContainer"/> come in pairs any number of times; the studio is mounted into the newest container and unmounted
/// from the one that went away, which keeps every document across them. A container that is offered before the files are ready waits for them.
/// </para>
/// <para>
/// Everything runs on the UI thread. A session without a studio has a mount point that does nothing.
/// </para>
/// </remarks>
public sealed class StudioMount
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly Func<Task> _prepareAsync;
	private readonly Func<bool> _isClosing;

	private ISessionStudio? _studio;
	private object? _container;
	private object? _mountedInto;
	private bool _isReady;

	/// <summary>
	/// Creates the mount point.
	/// </summary>
	/// <param name="studio">The studio of the session, or <see langword="null"/> when it has none.</param>
	/// <param name="prepareAsync">Makes the files that the studio needs.</param>
	/// <param name="isClosing">Tells whether the session is closing or closed.</param>
	public StudioMount(ISessionStudio? studio, Func<Task> prepareAsync, Func<bool> isClosing)
	{
		_studio = studio;
		_prepareAsync = prepareAsync;
		_isClosing = isClosing;
	}

	/// <summary>Gets a value indicating whether the studio is mounted into a container now.</summary>
	public bool IsMounted => _mountedInto is not null;

	/// <summary>Gets a value indicating whether the files are ready and the studio was started.</summary>
	public bool IsStarted => _isReady;

	/// <summary>
	/// Puts a new studio in the place of the one that stopped (a project folder was renamed, so the studio has to start again over the new paths). The files are ready already, so the new studio
	/// starts at once and is mounted into the container that the view has offered, when it has.
	/// </summary>
	/// <param name="studio">The new studio, not yet started, or <see langword="null"/> when none could be made.</param>
	public void Replace(ISessionStudio? studio)
	{
		_studio = studio;
		_mountedInto = null;

		if (!_isReady || _isClosing())
			return;

		_studio?.Start();

		TryMount();
	}

	/// <summary>
	/// Makes the files, starts the studio and, when the view has offered its container, mounts it.
	/// </summary>
	/// <returns><see langword="true"/> when the session goes on with its start; <see langword="false"/> when it is closing.</returns>
	public Task<bool> StartAsync()
		=> DeferredStudioMount.RunAsync(isPending: true, EnsureFilesAsync, OnFilesReady, _isClosing);

	/// <summary>
	/// Offers the container that the studio is shown in. A container that comes before the files waits for them; a studio that is mounted into another container moves to this one.
	/// </summary>
	/// <param name="container">The container (a view object).</param>
	public void AttachContainer(object container)
	{
		_container = container;

		TryMount();
	}

	/// <summary>
	/// Takes the studio out of a container whose view went away. A container that is not the one that the studio is shown in (a newer one was offered first) is ignored, so the order in
	/// which the old view goes away and the new view appears does not matter.
	/// </summary>
	/// <param name="container">The container that went away.</param>
	public void DetachContainer(object container)
	{
		if (ReferenceEquals(_container, container))
			_container = null;

		if (_studio is null || !ReferenceEquals(_mountedInto, container))
			return;

		_mountedInto = null;
		_studio.Unmount(container);
	}

	private async Task EnsureFilesAsync()
	{
		try
		{
			await _prepareAsync();
		}
		catch (OperationCanceledException)
		{
			// The user canceled the start; the shell closes the session, and the studio is not started.
		}
		catch (Exception exception)
		{
			// The project opens without what could not be made; nothing else depends on the files.
			s_logger.Warn(exception, "The files that the studio needs could not be made.");
		}
	}

	private void OnFilesReady()
	{
		_isReady = true;

		_studio?.Start();

		TryMount();
	}

	private void TryMount()
	{
		if (_studio is null || !_isReady || _container is null || ReferenceEquals(_mountedInto, _container) || _isClosing())
			return;

		_mountedInto = _container;
		_studio.Mount(_container);
	}
}
