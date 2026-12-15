using NLog;
using System;
using System.Runtime.InteropServices;
using System.Windows;
using TombIDE.Presentation.Shell;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The clipboard of the user, for Copy Full Path of the Game page. A clipboard that another program holds for the moment refuses the text; that is logged and nothing is copied, because the user
/// can ask again.
/// </summary>
public sealed class WpfTextClipboard : ITextClipboard
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public void SetText(string text)
	{
		try
		{
			Clipboard.SetText(text);
		}
		catch (Exception exception) when (exception is ExternalException or InvalidOperationException)
		{
			s_logger.Warn(exception, "The text could not be put on the clipboard.");
		}
	}
}
