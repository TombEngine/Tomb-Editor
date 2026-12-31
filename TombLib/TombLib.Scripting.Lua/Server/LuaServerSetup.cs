using Nickelony.Lsp.Lua;
using Nickelony.Lsp.Provider;
using Nickelony.Lsp.Provider.Abstractions;
using System.IO;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Lua.Server;

/// <summary>
/// Creates the pieces of the Lua language server integration that do not depend on an engine: the server profile, the provider options and
/// the language server provider of a binding.
/// </summary>
/// <remarks>
/// The profile carries no engine settings. API stubs, library folders and suppressed diagnostics are the project's configuration
/// (<c>.luarc.json</c> and the stub folder in the script root), which the server reads itself, so the same setup works for every engine
/// and when the project is opened in another editor.
/// </remarks>
public static class LuaServerSetup
{
	private const string ExecutableFileName = "lua-language-server.exe";

	/// <summary>
	/// Creates the profile of the Lua language server with its default settings.
	/// </summary>
	/// <returns>The server profile.</returns>
	public static LanguageServerProfile CreateProfile()
		=> LuaLanguageServerProfileFactory.Create();

	/// <summary>
	/// Creates the options of the language server provider of a binding: the defaults, plus the report of the diagnostics of files that are not
	/// open, which the project-wide Problems scope reads.
	/// </summary>
	/// <returns>The provider options.</returns>
	public static LanguageServerFeatureProviderOptions CreateProviderOptions()
		=> LanguageServerFeatureProviderOptions.Default with { ReportWorkspaceDiagnostics = true };

	/// <summary>
	/// Gets the path of the bundled language server executable.
	/// </summary>
	/// <param name="resources">The locator of the content files that ship with the application.</param>
	/// <returns>The path of the executable when it exists; otherwise, <see langword="null"/>, which leaves the language features unavailable.</returns>
	public static string? GetExecutablePath(IScriptResourceLocator resources)
	{
		string path = resources.GetPath(ScriptResourceArea.Tide, "LuaLS", "bin", ExecutableFileName);

		return File.Exists(path) ? path : null;
	}

	/// <summary>
	/// Creates the language server provider of a binding. The provider starts the server lazily, on the first document or the first
	/// workspace-wide request.
	/// </summary>
	/// <param name="binding">The binding; its root is the workspace folder of the server.</param>
	/// <returns>A new provider, which the caller disposes.</returns>
	public static ILanguageServerFeatureProvider CreateProvider(LanguageBindingContext binding)
	{
		return new LanguageServerFeatureProvider(
			CreateProfile(),
			[binding.BindingRoot],
			GetExecutablePath(binding.Resources),
			options: CreateProviderOptions(),
			logger: binding.Logger);
	}
}
