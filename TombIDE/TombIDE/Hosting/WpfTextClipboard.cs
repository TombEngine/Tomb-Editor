using NLog;
using System;
using System.Runtime.InteropServices;
using TombIDE.Presentation.Shell;
using TombLib.WPF;

namespace TombIDE.Hosting;

/// <summary>
/// The clipboard of the user, for Copy Full Path of the Game page. A clipboard that another program holds is asked again a few times; when it stays held the text is not copied and that is
/// logged, because the user can ask again.
/// </summary>
public sealed class WpfTextClipboard : ITextClipboard
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public void SetText(string text)
	{
		try
		{
			ClipboardText.SetText(text);
		}
		catch (Exception exception) when (exception is ExternalException or InvalidOperationException)
		{
			s_logger.Warn(exception, "The text could not be put on the clipboard.");
		}
	}
}
