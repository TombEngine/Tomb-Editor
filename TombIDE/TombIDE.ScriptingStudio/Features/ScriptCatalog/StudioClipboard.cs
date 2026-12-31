using System.Runtime.InteropServices;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// The clipboard of Windows.
/// </summary>
internal sealed class StudioClipboard : IStudioClipboard
{
	private static readonly NLog.Logger s_logger = NLog.LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	/// <remarks>
	/// Another process can hold the clipboard for a moment (it is shared, and a clipboard manager looks at it): the copy is tried a few times, and a failure is logged and
	/// ignored, as it is no reason for the user's key press to crash the window.
	/// </remarks>
	public void SetText(string text)
	{
		try
		{
			ClipboardText.SetText(text);
		}
		catch (ExternalException exception)
		{
			s_logger.Warn(exception, "The clipboard was held by another process, so the text was not copied.");
		}
	}
}
