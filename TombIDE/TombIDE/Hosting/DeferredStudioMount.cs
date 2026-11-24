#nullable enable

using System;
using System.Threading.Tasks;

namespace TombIDE.Hosting
{
	/// <summary>
	/// The part of the start of the main window that waits for the TEN API files of the project and then mounts the Scripting Studio (phase 10 part A review 4).
	/// </summary>
	/// <remarks>
	/// <para>
	/// The files are generated on a pool thread behind the loading cover, and the title bar still closes the window meanwhile. A close that begins while the files are generated stops
	/// the studio (which cannot be mounted any more) and closes the form, so what finishes afterwards must neither mount the studio nor show the loading dialog over a form that is closing.
	/// </para>
	/// </remarks>
	internal static class DeferredStudioMount
	{
		/// <summary>
		/// Waits for the files, mounts the studio, and tells whether the loading dialog is to be shown.
		/// </summary>
		/// <param name="isPending">Whether the files were missing when the window was made, so the studio has not been mounted yet.</param>
		/// <param name="ensureFilesAsync">Generates the files; it handles its own failures.</param>
		/// <param name="mount">Mounts the studio.</param>
		/// <param name="isClosing">Tells whether the window is closing or closed.</param>
		/// <returns><see langword="true"/> when the window goes on with its start; <see langword="false"/> when it is closing and nothing was mounted.</returns>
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
}
