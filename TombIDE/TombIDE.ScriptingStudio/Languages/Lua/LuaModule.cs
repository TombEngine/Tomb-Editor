using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.StatusBar;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua;
using TombLib.Scripting.Lua.Server;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// The studio's module for Lua: the Lua files of any engine that scripts in Lua.
/// </summary>
/// <remarks>
/// <para>
/// Every Lua binding of the profile owns one language server provider through its feature set, which starts the server lazily, on the first Lua document or the first
/// workspace-wide request, with the root of the binding as its workspace folder; the server path comes from the resource locator, and a server that is not installed leaves the
/// features unavailable, which is a problem in the list and a state in the status bar, never an error. The server is configured by the <c>.luarc.json</c> of the
/// project and nothing else: the module calls no engine service, repeats no setting of the server, and knows no stub folder, no engine and no constant of an engine. What the
/// module adds around the server: the settings page, the restart command (it recreates the feature set and gives the open files the new providers), a status segment and a problem
/// for each server, the report of the open documents to it (<see cref="LuaDocumentSync"/>: the editor does not do that, so without it the server knows only the saved files), and the read-only marking of the library files that the <c>.luarc.json</c> lists. The events of a provider come from its own threads and are posted to the UI
/// dispatcher.
/// </para>
/// </remarks>
internal sealed class LuaModule : IStudioLanguageModule
{
	private readonly IServiceProvider _services;
	private readonly bool _serverIsBundled;
	private readonly Dictionary<ActiveBinding, LuaLibraryFiles> _libraries = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="LuaModule"/> class.
	/// </summary>
	/// <param name="services">The services of the project scope.</param>
	public LuaModule(IServiceProvider services)
	{
		_services = services;

		LuaServerOverride? serverOverride = services.GetService<LuaServerOverride>();

		_serverIsBundled = serverOverride is null;

		var inner = serverOverride is null ? new LuaLanguage() : new LuaLanguage(serverOverride.CreateProvider);

		Language = new StudioLuaLanguage(inner, () => services.GetRequiredService<ISettings>().Get(LuaSettings.UseServer));
	}

	/// <inheritdoc/>
	public ScriptLanguageId LanguageId => LuaIds.Language;

	/// <inheritdoc/>
	public IScriptLanguage Language { get; }

	/// <inheritdoc/>
	public IDisposable Register(StudioModuleContext context)
	{
		return DisposableList.Create(registrations =>
		{
			_ = registrations.Add(context.Settings.Register(LuaSettings.All));
			_ = registrations.Add(context.Commands.Register("studio.lua", new LuaCommands(context.Bindings, _services.GetRequiredService<DocumentSession>(), _services.GetRequiredService<ILocalizationService>(), _services.GetRequiredService<ILoggerFactory>().CreateLogger<LuaCommands>()).Create()));
		});
	}

	/// <inheritdoc/>
	public Func<string, bool>? GetLibraryFilter(ActiveBinding binding)
	{
		if (!_libraries.TryGetValue(binding, out LuaLibraryFiles? library))
			return null;

		IReadOnlyList<string> folders = library.GetFolders();

		return folders.Count == 0 ? null : path => LuaProjectConfiguration.IsInLibrary(path, folders);
	}

	/// <inheritdoc/>
	public IReadOnlyList<string> GetLibraryFolders(ActiveBinding binding)
		=> _libraries.TryGetValue(binding, out LuaLibraryFiles? library) ? library.GetFolders() : [];

	/// <inheritdoc/>
	public IDisposable Activate(ActiveBinding binding)
	{
		return DisposableList.Create(registrations =>
		{
			_ = registrations.Add(new LuaServerWatcher(
				binding,
				_services.GetRequiredService<StatusBarService>(),
				_services.GetRequiredService<ProblemsService>(),
				_services.GetRequiredService<IUiDispatcher>(),
				_services.GetRequiredService<ILocalizationService>(),
				_services.GetRequiredService<ILoggerFactory>().CreateLogger<LuaServerWatcher>(),
				_serverIsBundled));

			var library = new LuaLibraryFiles(binding, _services.GetRequiredService<DocumentSession>());

			_libraries[binding] = library;

			_ = registrations.Add(library);
			_ = registrations.Add(new LuaDocumentSync(binding, _services.GetRequiredService<DocumentSession>(), _services.GetRequiredService<LanguageBindingRegistry>()));
			_ = registrations.Add(new Unregistration(() => _ = _libraries.Remove(binding)));
		});
	}

	private sealed class Unregistration(Action unregister) : IDisposable
	{
		public void Dispose()
			=> unregister();
	}
}
