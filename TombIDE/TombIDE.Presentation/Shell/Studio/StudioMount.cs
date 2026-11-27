using NLog;
using System;
using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// The mount point of the studio of one session (plan step 4.8): the studio mounts once its files are ready and the view of the session has offered a container for it, whichever
/// of the two comes last. A session that is closing mounts nothing.
/// </summary>
/// <remarks>
/// The view calls <see cref="AttachContainer"/> when the region of the studio exists (a WPF panel, in the new IDE), and the session calls <see cref="StartAsync"/> when it opens.
/// Everything runs on the UI thread. A session without a studio has a mount point that does nothing.
/// </remarks>
public sealed class StudioMount
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ISessionStudio? _studio;
	private readonly Func<Task> _prepareAsync;
	private readonly Func<bool> _isClosing;

	private object? _container;
	private bool _isReady;
	private bool _isMounted;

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

	/// <summary>Gets a value indicating whether the studio is mounted.</summary>
	public bool IsMounted => _isMounted;

	/// <summary>
	/// Makes the files and, when the view has offered its container, mounts the studio.
	/// </summary>
	/// <returns><see langword="true"/> when the session goes on with its start; <see langword="false"/> when it is closing.</returns>
	public Task<bool> StartAsync()
		=> DeferredStudioMount.RunAsync(isPending: true, EnsureFilesAsync, OnFilesReady, _isClosing);

	/// <summary>
	/// Offers the container that the studio mounts into. A container that comes before the files waits for them.
	/// </summary>
	/// <param name="container">The container (a view object).</param>
	public void AttachContainer(object container)
	{
		_container = container;

		TryMount();
	}

	private async Task EnsureFilesAsync()
	{
		try
		{
			await _prepareAsync();
		}
		catch (OperationCanceledException)
		{
			// The user canceled the start; the shell closes the session, and the studio is not mounted.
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

		TryMount();
	}

	private void TryMount()
	{
		if (_studio is null || !_isReady || _isMounted || _container is null || _isClosing())
			return;

		_isMounted = true;
		_studio.Mount(_container);
	}
}
