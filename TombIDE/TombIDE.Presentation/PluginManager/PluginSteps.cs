using CommunityToolkit.Mvvm.Messaging;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// What belongs to every change of the plugins of an open project.
/// </summary>
public static class PluginSteps
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Tells everything that follows the plugins that they were installed, removed, deployed or read again: first the recipients of <see cref="PluginsChangedMessage"/>, then the Scripting Studio, which
	/// reads the plugin mnemonics again.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="cancellationToken">A token that cancels the request to the studio.</param>
	/// <returns>A task that ends when the studio has been told. It fails when the studio cannot follow; the plugins are changed all the same.</returns>
	public static Task TellChangedAsync(ProjectSessionViewModel session, CancellationToken cancellationToken = default)
	{
		_ = session.Messenger.Send(new PluginsChangedMessage(session.Session));

		return session.ScriptRequests.PluginsChangedAsync(cancellationToken);
	}

	/// <summary>
	/// Lets everything follow a change that the page of the Plugin Manager did not make: what <see cref="TellChangedAsync"/> tells, and the list of the page, which is read again. A studio that cannot follow
	/// and a list that cannot be read are only logged, because the plugins are changed all the same.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="select">The folder of the plugin to select in the list, or <see langword="null"/> to leave the selection to the list.</param>
	/// <param name="cancellationToken">A token that cancels the request to the studio.</param>
	/// <returns>A task that ends when the list has been read, or when a newer read of the page does it. It does not fail because of the list or the studio.</returns>
	public static async Task FollowAsync(ProjectSessionViewModel session, string? select, CancellationToken cancellationToken = default)
	{
		try
		{
			await TellChangedAsync(session, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Warn(exception, "The Scripting Studio of {0} could not follow a change of the plugins.", session.Name);
		}

		if (session.GetPage(ShellPageIds.Plugins) is not PluginManagerPageViewModel page)
			return;

		try
		{
			await page.List.ReloadAsync(select).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Warn(exception, "The plugins of {0} could not be read again after a change.", session.Name);
		}
	}
}

/// <summary>
/// The plugins of a project can be different now. It also comes when the list was only read again.
/// </summary>
/// <param name="Session">The session of Core whose plugins they are; a recipient ignores the message of another session.</param>
public sealed record PluginsChangedMessage(ProjectSession Session);
