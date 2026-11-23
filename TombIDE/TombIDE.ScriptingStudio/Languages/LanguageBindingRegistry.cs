using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Languages;

/// <summary>
/// The language bindings of the project that the studio serves, and the answer to which of them owns a file (plan T17, T37).
/// </summary>
/// <remarks>
/// <para>
/// A file belongs to the first binding of the engine profile, in profile order, whose include globs match and whose exclude globs do not
/// (<see cref="ScriptEngineProfileMatcher"/>); a file no binding owns, and a file whose binding has no module, opens as plain text. Nothing here
/// asks which engine the project is: the profile is the only input.
/// </para>
/// <para>
/// The registry creates an <see cref="ActiveBinding"/> for each binding whose language has a module, with the options of the binding parsed by
/// its language (a binding whose options have issues is logged and runs with the defaults of the language). It owns the bindings and disposes
/// them, which disposes their feature sets. The activation of the modules is a startup step of its own (<see cref="LanguageActivationStep"/>), so the
/// registry itself depends on no service that depends on the documents.
/// </para>
/// </remarks>
internal sealed class LanguageBindingRegistry : IAsyncDisposable
{
	private readonly ILogger _logger;
	private readonly List<ActiveBinding> _bindings = [];

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="LanguageBindingRegistry"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the project, whose profile lists the bindings.</param>
	/// <param name="modules">The language modules of the studio.</param>
	/// <param name="documents">The access to the documents that the features of a binding read.</param>
	/// <param name="loggers">The logger factory; a binding logs through its own logger.</param>
	/// <exception cref="InvalidOperationException">Two modules serve the same language.</exception>
	public LanguageBindingRegistry(ScriptWorkspace workspace, IEnumerable<IStudioLanguageModule> modules, DocumentAccess documents, ILoggerFactory loggers)
	{
		_logger = loggers.CreateLogger<LanguageBindingRegistry>();

		Workspace = workspace;
		Matcher = new ScriptEngineProfileMatcher(workspace.Profile, workspace.ScriptFolder);

		var byLanguage = new Dictionary<ScriptLanguageId, IStudioLanguageModule>();

		foreach (IStudioLanguageModule module in modules)
		{
			if (!byLanguage.TryAdd(module.LanguageId, module))
				throw new InvalidOperationException($"Two language modules serve the language '{module.LanguageId}'.");
		}

		foreach (LanguageBinding binding in workspace.Profile.Languages)
		{
			if (!byLanguage.TryGetValue(binding.Language, out IStudioLanguageModule? module))
			{
				_logger.LogDebug("The binding {Binding} has no language module, so its files open as plain text.", binding.Key);

				continue;
			}

			object? options = ParseOptions(module, binding);
			var context = LanguageBindingContext.Create(workspace, binding, options, documents, loggers.CreateLogger("Scripting." + binding.Key));

			_bindings.Add(new ActiveBinding(binding, module, options, context));
		}
	}

	/// <summary>
	/// Gets the workspace of the project.
	/// </summary>
	public ScriptWorkspace Workspace { get; }

	/// <summary>
	/// Gets the matcher of the profile: which binding owns a file, which builders a save triggers, which files the engine requires.
	/// </summary>
	public ScriptEngineProfileMatcher Matcher { get; }

	/// <summary>
	/// Gets the bindings that the studio serves, in profile order.
	/// </summary>
	public IReadOnlyList<ActiveBinding> Bindings => _bindings;

	/// <summary>
	/// Gets the bindings of one language, in profile order.
	/// </summary>
	/// <param name="language">The language.</param>
	/// <returns>The bindings; none when the profile does not bind the language or no module serves it.</returns>
	public IReadOnlyList<ActiveBinding> GetBindings(ScriptLanguageId language)
		=> [.. _bindings.Where(binding => binding.Binding.Language == language)];

	/// <summary>
	/// Finds the binding that owns a file.
	/// </summary>
	/// <param name="filePath">The full path of the file.</param>
	/// <returns>The binding, or <see langword="null"/> when no served binding owns the file and it opens as plain text.</returns>
	public ActiveBinding? FindBinding(string filePath)
	{
		if (Matcher.FindBinding(filePath) is not { } owner)
			return null;

		BindingKey key = owner.Key;

		return _bindings.FirstOrDefault(binding => binding.Key == key);
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		// Reverse of activation order: the later bindings may lean on the earlier ones.
		for (int i = _bindings.Count - 1; i >= 0; i--)
			await _bindings[i].DisposeAsync().ConfigureAwait(true);
	}

	private object? ParseOptions(IStudioLanguageModule module, LanguageBinding binding)
	{
		ScriptLanguageOptionsResult result = module.Language.ParseOptions(module.AdjustOptions(binding, Workspace));

		if (result.Succeeded)
			return result.Options;

		foreach (ScriptLanguageOptionsIssue issue in result.Issues)
			_logger.LogWarning("The options of the binding {Binding} have an issue at {Path}: {Message}", binding.Key, issue.OptionName, issue.Message);

		return module.Language.ParseOptions(null).Options;
	}
}
