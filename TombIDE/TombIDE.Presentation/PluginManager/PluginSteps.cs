using CommunityToolkit.Mvvm.Messaging;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// What belongs to every change of the plugins of an open project.
/// </summary>
public static class PluginSteps
{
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
}

/// <summary>
/// The plugins of a project can be different now. It also comes when the list was only read again.
/// </summary>
/// <param name="Session">The session of Core whose plugins they are; a recipient ignores the message of another session.</param>
public sealed record PluginsChangedMessage(ProjectSession Session);
