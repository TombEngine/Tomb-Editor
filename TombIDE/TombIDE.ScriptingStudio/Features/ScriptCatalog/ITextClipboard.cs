using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// Puts text on the clipboard of the system: a seam, so the tests of the Script Catalog do not touch the clipboard of the user.
/// </summary>
internal interface ITextClipboard
{
	/// <summary>
	/// Puts text on the clipboard.
	/// </summary>
	/// <param name="text">The text.</param>
	void SetText(string text);
}

/// <summary>
/// The clipboard of Windows.
/// </summary>
internal sealed class WindowsTextClipboard : ITextClipboard
{
	private static readonly NLog.Logger s_logger = NLog.LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	/// <remarks>
	/// Another process can hold the clipboard for a moment (it is shared, and a clipboard manager looks at it): the copy is tried a few times, and a failure is logged and
	/// ignored, as it is no reason for the user's key press to crash the window.
	/// </remarks>
	public void SetText(string text)
	{
		for (int attempt = 0; attempt < 5; attempt++)
		{
			try
			{
				Clipboard.SetDataObject(text, copy: true);

				return;
			}
			catch (ExternalException) when (attempt < 4)
			{
				Thread.Sleep(30);
			}
			catch (ExternalException exception)
			{
				s_logger.Warn(exception, "The clipboard was held by another process, so the text was not copied.");
			}
		}
	}
}
