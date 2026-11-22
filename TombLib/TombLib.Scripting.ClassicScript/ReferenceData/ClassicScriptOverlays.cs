using System;
using System.Collections.Generic;
using System.Linq;
using TRNGScriptCompiler;

namespace TombLib.Scripting.ClassicScript.ReferenceData;

/// <summary>
/// Creates the overlay of the unsaved buffers that the language service and the compiler read instead of the files on disk.
/// </summary>
internal static class ClassicScriptOverlays
{
	/// <summary>
	/// Creates the overlay of the unsaved buffers of the application.
	/// </summary>
	/// <param name="host">What the application supplies, or <see langword="null"/> for a language without a host.</param>
	/// <returns>The overlay, or <see langword="null"/> when the application has no buffer or reports paths that cannot form one.</returns>
	public static VirtualFileSystem? Create(ClassicScriptLanguageHost? host)
	{
		if (host is null)
			return null;

		// The buffers are read on the thread of the application, whatever thread asks.
		IReadOnlyDictionary<string, string> buffers = host.Dispatcher.CheckAccess() ? host.GetOpenBuffers() : host.Dispatcher.Invoke(host.GetOpenBuffers);

		return Create(buffers);
	}

	/// <summary>
	/// Creates the overlay of some buffers.
	/// </summary>
	/// <param name="buffers">The unsaved text, keyed by full path.</param>
	/// <returns>The overlay, or <see langword="null"/> when there is no buffer or a path cannot be part of an overlay.</returns>
	public static VirtualFileSystem? Create(IReadOnlyDictionary<string, string> buffers)
	{
		if (buffers.Count == 0)
			return null;

		try
		{
			return new VirtualFileSystem(buffers.GroupBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).ToDictionary(group => group.Key, group => group.First().Value));
		}
		catch (ArgumentException)
		{
			// A path no file can have is no part of the project; the files are read from the disk instead.
			return null;
		}
	}
}
