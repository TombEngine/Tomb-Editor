#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Host;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Shared.Messaging.Scripting;

namespace TombIDE.Hosting;

/// <summary>
/// Lets the old WPF studio answer the new host contract, until it is deleted at the end of phase 5 (plan T23).
/// </summary>
/// <param name="shellFactory">The factory of the old studio's shell, which takes an <c>IDE</c>.</param>
/// <param name="messenger">The messenger that the old studio uses to ask TombIDE to close.</param>
internal sealed class LegacyScriptingStudioHostFactory(IScriptingStudioShellFactory shellFactory, IMessenger messenger) : IScriptingStudioHostFactory
{
	/// <inheritdoc/>
	public IScriptingStudioHost Create(IScriptingStudioProjectSource project)
	{
		if (project is not GameProjectScriptingSource source)
			throw new ArgumentException("The old studio can only be hosted over the TombIDE project.", nameof(project));

		return new LegacyHost(shellFactory.Create(source.Ide), source, messenger);
	}

	private sealed class LegacyHost : IScriptingStudioHost
	{
		private readonly IScriptingStudioShell _shell;
		private readonly GameProjectScriptingSource _source;
		private readonly IMessenger _messenger;

		public LegacyHost(IScriptingStudioShell shell, GameProjectScriptingSource source, IMessenger messenger)
		{
			_shell = shell;
			_source = source;
			_messenger = messenger;
			Requests = new LegacyScriptingRequests(source.Ide);

			_messenger.Register<LegacyHost, ScriptingRequestCloseMessage>(this, static (recipient, _) => recipient.ExitRequested?.Invoke(recipient, EventArgs.Empty));
		}

		public event EventHandler? ExitRequested;

		public IScriptingStudioRequests Requests { get; }

		// The old studio signals background changes through the IDE itself (the side bar listens), so nothing is raised here.
		public event EventHandler? ExternalContentChanged
		{
			add { }
			remove { }
		}

		public void Mount(Control hostContainer, Form ownerForm)
			=> _shell.Mount(hostContainer, ownerForm);

		// The old studio answers synchronously, through a nested dispatcher frame (the stopgap of plan section 0). It goes with the old studio.
		public Task<bool> RequestCloseAsync()
			=> Task.FromResult(_source.Ide.CanClose());

		public async Task StopAsync()
		{
			_messenger.UnregisterAll(this);

			await _shell.StopAsync().ConfigureAwait(true);
		}

		public void NotifyMainWindowFocusChanged(bool isFocused)
			=> _shell.NotifyMainWindowFocusChanged(isFocused);

		public void NotifyHostTabActivated()
			=> _shell.NotifyHostTabActivated();

		public async ValueTask DisposeAsync()
			=> await _shell.DisposeAsync().ConfigureAwait(true);
	}
}

/// <summary>
/// Registers the old studio behind the host contract.
/// </summary>
internal static class LegacyScriptingStudioHostServiceCollectionExtensions
{
	/// <summary>
	/// Registers the adapter that lets the old WPF studio answer <see cref="IScriptingStudioHostFactory"/>. Register it with the old studio's own composition, never with the new one.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	public static IServiceCollection AddLegacyScriptingStudioHost(this IServiceCollection services)
	{
		services.AddSingleton<IScriptingStudioHostFactory, LegacyScriptingStudioHostFactory>();

		return services;
	}
}
