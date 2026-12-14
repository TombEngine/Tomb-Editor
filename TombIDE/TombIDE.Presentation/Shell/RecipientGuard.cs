using NLog;
using System;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// Keeps a recipient of the messenger from stopping the others: the messenger hands a message to its recipients one after the other, and an exception of one would keep it from the rest.
/// </summary>
internal static class RecipientGuard
{
	/// <summary>
	/// Runs what a recipient does with a message; an exception is logged and does not reach the messenger.
	/// </summary>
	/// <param name="logger">The logger of the recipient.</param>
	/// <param name="recipient">The name of the recipient, for the log.</param>
	/// <param name="receive">What the recipient does.</param>
	public static void Run(Logger logger, string recipient, Action receive)
	{
		try
		{
			receive();
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			logger.Error(exception, "{0} could not handle a message of the messenger.", recipient);
		}
	}
}
