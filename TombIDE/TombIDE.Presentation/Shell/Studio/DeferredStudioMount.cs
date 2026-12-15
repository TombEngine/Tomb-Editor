using System;
using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// The part of the start of a session that waits for the files that the studio needs and then mounts it (plan step 4.8, from the <c>DeferredStudioMount</c> of the old IDE).
/// </summary>
/// <remarks>
/// The files are made on a pool thread behind the loading view, and the user can still close the window or the session meanwhile. A close that begins while the files are made
/// stops the studio (which cannot be mounted any more), so what finishes afterwards must neither mount the studio nor go on with the start of a session that is closing.
/// </remarks>
public static class DeferredStudioMount
{
	/// <summary>
	/// Waits for the files, mounts the studio, and tells whether the start goes on.
	/// </summary>
	/// <param name="isPending">Whether the files are missing, so the studio is not ready to mount yet.</param>
	/// <param name="ensureFilesAsync">Makes the files; it handles its own failures.</param>
	/// <param name="mount">Mounts the studio.</param>
	/// <param name="isClosing">Tells whether the session is closing or closed.</param>
	/// <returns><see langword="true"/> when the session goes on with its start; <see langword="false"/> when it is closing and nothing was mounted.</returns>
	public static async Task<bool> RunAsync(bool isPending, Func<Task> ensureFilesAsync, Action mount, Func<bool> isClosing)
	{
		if (isPending)
		{
			await ensureFilesAsync();

			if (isClosing())
				return false;

			mount();
		}

		return !isClosing();
	}
}
