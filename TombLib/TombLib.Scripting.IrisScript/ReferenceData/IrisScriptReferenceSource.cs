using IrisScript;
using IrisScript.LanguageService;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.IrisScript.Compilers;

namespace TombLib.Scripting.IrisScript.ReferenceData;

/// <summary>
/// Gives the IrisScript providers the reference data of IrisScript (commands, constants, plugin constants, slots) for one
/// binding, through one <see cref="IrisScriptEnvironmentCache"/>.
/// </summary>
/// <remarks>
/// <para>
/// A binding creates one source from its compiler options and the overlay of its unsaved buffers. The environment is read again
/// only when a file it depends on changed (the constants file, <c>Objects.h</c>, a plugin script, on disk or in the overlay); the
/// check costs a few file stats, so <see cref="Environment"/> repeats it at most once every <see cref="RecheckInterval"/>, and
/// <see cref="Refresh"/> forces it.
/// </para>
/// <para>
/// <see cref="Default"/> is the source that serves the callers that have no binding (the current WPF studio, the plugin deployment):
/// the constants file next to the application and the plugin scripts of the internal NG Center folder.
/// </para>
/// </remarks>
public sealed class IrisScriptReferenceSource
{
	private static readonly Lazy<IrisScriptReferenceSource> s_default = new(CreateDefault);

	private static string s_defaultPluginDirectory = IrisScriptCompilerPaths.Default.InternalNGCDirectory;

	private readonly object _gate = new();
	private readonly Func<IrisScriptCompilerOptions> _createOptions;
	private readonly Func<VirtualFileSystem?>? _getOverlay;
	private readonly Stopwatch _sinceCheck = new();

	private IrisScriptEnvironmentCache _cache = new();
	private IrisScriptEnvironment? _current;
	private int _version;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptReferenceSource"/> class.
	/// </summary>
	/// <param name="createOptions">Creates the compiler options of the binding, on each check of the environment.</param>
	/// <param name="getOverlay">
	/// Creates the overlay of the unsaved buffers (full path to text), or <see langword="null"/> for a source that reads the disk only.
	/// It is called whenever the environment is checked, from any thread, before the source takes its own lock, and it must not wait
	/// for another thread that may be using the source.
	/// </param>
	/// <param name="recheckInterval">How long a checked environment is trusted, or <see langword="null"/> for 250 ms.</param>
	public IrisScriptReferenceSource(Func<IrisScriptCompilerOptions> createOptions, Func<VirtualFileSystem?>? getOverlay = null, TimeSpan? recheckInterval = null)
	{
		_createOptions = createOptions;
		_getOverlay = getOverlay;

		RecheckInterval = recheckInterval ?? TimeSpan.FromMilliseconds(250.0);
	}

	/// <summary>
	/// Gets the source of the callers that have no binding.
	/// </summary>
	public static IrisScriptReferenceSource Default => s_default.Value;

	/// <summary>
	/// Gets how long a checked environment is trusted before <see cref="Environment"/> checks the files again.
	/// </summary>
	public TimeSpan RecheckInterval { get; }

	/// <summary>
	/// Gets the number of times the environment was replaced, so a caller that derives data from it knows when to derive it again.
	/// </summary>
	public int Version => Volatile.Read(ref _version);

	/// <summary>
	/// Gets the current environment, which is read again when a file of it changed since the last check.
	/// </summary>
	public IrisScriptEnvironment Environment
	{
		get
		{
			lock (_gate)
			{
				if (IsTrusted())
					return _current!;
			}

			// The overlay is taken outside the lock: the callback is the caller's, and a lock held across it can join a cycle.
			VirtualFileSystem? overlay = _getOverlay?.Invoke();

			lock (_gate)
			{
				// Another thread may have checked while this one made the overlay.
				return IsTrusted() ? _current! : Check(overlay);
			}
		}
	}

	/// <summary>
	/// Gets the reference data of the current environment.
	/// </summary>
	public IrisScriptReference Reference => Environment.Reference;

	/// <summary>
	/// Checks the files of the environment now and reads the environment again when one changed.
	/// </summary>
	/// <returns>The current environment.</returns>
	public IrisScriptEnvironment Refresh()
	{
		VirtualFileSystem? overlay = _getOverlay?.Invoke();

		lock (_gate)
			return Check(overlay);
	}

	/// <summary>
	/// Reads the environment again, whether or not a file of it changed.
	/// </summary>
	/// <returns>The new environment.</returns>
	public IrisScriptEnvironment Reload()
	{
		VirtualFileSystem? overlay = _getOverlay?.Invoke();

		lock (_gate)
		{
			_cache = new IrisScriptEnvironmentCache();

			return Check(overlay);
		}
	}

	/// <summary>
	/// Sets the plugin folder of <see cref="Default"/> (the folder the plugin deployment synchronizes the plugin scripts into) and
	/// reads the environment again.
	/// </summary>
	/// <param name="pluginDirectory">The plugin folder.</param>
	internal static void SetDefaultPluginDirectory(string pluginDirectory)
	{
		Volatile.Write(ref s_defaultPluginDirectory, pluginDirectory);
		Default.Reload();
	}

	private static IrisScriptReferenceSource CreateDefault()
		=> new(() => CreateDefaultOptions(AppContext.BaseDirectory, Volatile.Read(ref s_defaultPluginDirectory)));

	// The slots come from the stock Objects.h of the program, as the compiler and the sources of the bindings read them, so a caller without a binding lists the same names (parity recheck P9).
	internal static IrisScriptCompilerOptions CreateDefaultOptions(string programDirectory, string pluginDirectory)
		=> new()
		{
			EngineDirectory = string.Empty,
			ScriptDirectory = string.Empty,
			ConstantsFilePath = Path.Combine(programDirectory, "scripter_constants.txt"),
			PluginDirectory = pluginDirectory,
			DefaultObjectsHeaderPath = ObjectsHeader.GetDefaultPath(programDirectory)
		};

	// Runs under the lock.
	private bool IsTrusted()
		=> _current is not null && _sinceCheck.IsRunning && _sinceCheck.Elapsed < RecheckInterval;

	// Runs under the lock: the options are created for each check, and a changed environment bumps the version.
	private IrisScriptEnvironment Check(VirtualFileSystem? overlay)
	{
		IrisScriptEnvironment environment = _cache.GetEnvironment(_createOptions(), overlay);

		if (!ReferenceEquals(environment, _current))
		{
			_current = environment;
			Interlocked.Increment(ref _version);
		}

		_sinceCheck.Restart();

		return environment;
	}
}
