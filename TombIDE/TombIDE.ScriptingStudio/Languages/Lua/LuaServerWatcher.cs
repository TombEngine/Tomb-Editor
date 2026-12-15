using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.StatusBar;
using TombLib.Scripting.Building;
using TombLib.Scripting.Lua.Server;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// Follows the language server of one Lua binding (plan phase 6, Lua module): a status segment with its state, and one problem in the Problems list while the
/// server is missing or failed to start.
/// </summary>
/// <remarks>
/// <para>
/// The server starts when something asks for the features of the binding (T35), so the segment says "not started" until then. The provider tells the studio
/// of a startup failure and of the capabilities that its server negotiated (the server is ready when it has some), from threads of its own, so every event is
/// posted to the UI dispatcher. A server that is not installed is one problem with the path that was looked at, never a dialog, and a failed start is one problem with the reason;
/// either goes away when the server is ready. A restart ends the old provider and follows the new one.
/// </para>
/// </remarks>
internal sealed class LuaServerWatcher : IDisposable
{
	private readonly ActiveBinding _binding;
	private readonly ProblemsService _problems;
	private readonly IUiDispatcher _dispatcher;
	private readonly ILocalizationService _localization;
	private readonly ILogger _logger;
	private readonly TextBlock _text = new() { Padding = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
	private readonly IDisposable _segment;
	private readonly string _label;
	private readonly string _source;
	private readonly bool _serverIsBundled;

	private ILanguageServerFeatureProvider? _provider;
	private string? _executable;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="LuaServerWatcher"/> class, and shows the segment.
	/// </summary>
	/// <param name="binding">The binding whose server it follows.</param>
	/// <param name="bar">The status bar.</param>
	/// <param name="problems">The problems of the project.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="logger">The logger.</param>
	/// <param name="serverIsBundled">Whether the provider starts the bundled server executable, so a missing executable is a problem; a provider that a test supplies is no such server.</param>
	public LuaServerWatcher(ActiveBinding binding, StatusBarService bar, ProblemsService problems, IUiDispatcher dispatcher, ILocalizationService localization, ILogger logger, bool serverIsBundled)
	{
		_serverIsBundled = serverIsBundled;
		_binding = binding;
		_problems = problems;
		_dispatcher = dispatcher;
		_localization = localization;
		_logger = logger;

		// A project with two Lua bindings has two servers: the folder of the binding tells them apart.
		_label = Path.GetFileName(Path.TrimEndingDirectorySeparator(binding.Root));
		_source = localization.Format("~TombIDE.Problems.Source.Server", binding.Language.DisplayName, _label);

		_segment = bar.Register(new StatusBarSegment("lua.server." + binding.Key, StatusBarZone.Right, 20, _text));

		binding.FeaturesCreated += HandleFeaturesCreated;
		binding.FeaturesDisposing += HandleFeaturesDisposing;

		SetState(LuaServerState.NotStarted);

		if (binding.HasFeatures)
			Attach();
	}

	/// <summary>
	/// Gets the state of the server as the segment shows it.
	/// </summary>
	public LuaServerState State { get; private set; }

	/// <summary>
	/// Gets the text of the segment.
	/// </summary>
	public string Text => _text.Text;

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_binding.FeaturesCreated -= HandleFeaturesCreated;
		_binding.FeaturesDisposing -= HandleFeaturesDisposing;

		Detach();
		_problems.SetProblems(_source, []);
		_segment.Dispose();
	}

	private void HandleFeaturesCreated(object? sender, EventArgs e)
		=> Attach();

	private void HandleFeaturesDisposing(object? sender, EventArgs e)
	{
		Detach();
		_problems.SetProblems(_source, []);
		SetState(LuaServerState.NotStarted);
	}

	private void Attach()
	{
		Detach();

		if (_binding.GetFeatures().Features.DocumentSynchronization is not ILanguageServerFeatureProvider provider)
		{
			// The setting that turns the server off gives a feature set with no provider.
			SetState(LuaServerState.Off);

			return;
		}

		_provider = provider;
		_executable = LuaServerSetup.GetExecutablePath(_binding.Context.Resources);

		provider.StartupFailed += HandleStartupFailed;
		provider.CapabilitiesChanged += HandleCapabilitiesChanged;

		Refresh();
	}

	private void Detach()
	{
		if (_provider is null)
			return;

		_provider.StartupFailed -= HandleStartupFailed;
		_provider.CapabilitiesChanged -= HandleCapabilitiesChanged;
		_provider = null;
	}

	// A callback that the dispatcher runs after a restart belongs to a provider that is gone: it is dropped, so a stale failure never marks the new server failed.
	private void HandleStartupFailed(object? sender, StartupFailedEventArgs e)
		=> _dispatcher.Post(() =>
		{
			if (_isDisposed || !ReferenceEquals(sender, _provider))
				return;

			_logger.LogWarning(e.Failure.Exception, "The Lua language server of {Binding} did not start: {Message}", _binding.Key, e.Failure.Message);

			_problems.SetProblems(_source, [new ScriptProblem(null, null, DiagnosticSeverity.Error, _localization.Format("~TombIDE.Lua.StartupFailed", _label, e.Failure.Message), _source, e.Failure.Code)]);
			SetState(LuaServerState.Failed);
		});

	private void HandleCapabilitiesChanged(object? sender, EventArgs e)
		=> _dispatcher.Post(() =>
		{
			if (!_isDisposed && ReferenceEquals(sender, _provider))
				Refresh();
		});

	// What the provider reports now: ready, starting, or no server at all because its executable is not installed.
	private void Refresh()
	{
		if (_provider is not { } provider)
			return;

		if (_serverIsBundled && _executable is null)
		{
			_logger.LogWarning("The Lua language server executable was not found for {Binding}, so its Lua features are unavailable.", _binding.Key);

			_problems.SetProblems(_source, [new ScriptProblem(null, null, DiagnosticSeverity.Warning, _localization.Format("~TombIDE.Lua.ServerMissing", _label), _source, "serverMissing")]);
			SetState(LuaServerState.Missing);

			return;
		}

		if (provider.IsAvailable)
		{
			_problems.SetProblems(_source, []);
			SetState(LuaServerState.Ready);
		}
		else if (State != LuaServerState.Failed)
		{
			SetState(LuaServerState.Starting);
		}
	}

	private void SetState(LuaServerState state)
	{
		State = state;
		_text.Text = _localization.Format("~TombIDE.Lua.State." + state, _label);
	}
}

/// <summary>
/// The state of the language server of a Lua binding as the studio shows it.
/// </summary>
internal enum LuaServerState
{
	/// <summary>Nothing asked for the features of the binding yet, so no server runs.</summary>
	NotStarted,

	/// <summary>The setting turned the server off for this binding.</summary>
	Off,

	/// <summary>The server is starting or has not negotiated its capabilities yet.</summary>
	Starting,

	/// <summary>The server is ready.</summary>
	Ready,

	/// <summary>The server executable is not installed, so the Lua features are unavailable.</summary>
	Missing,

	/// <summary>The server failed to start.</summary>
	Failed
}
