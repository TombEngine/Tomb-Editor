using Nickelony.Toolkit.Subprocess;
using TombLib.Scripting.Building;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Compilers;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.IrisScript.Building;

internal sealed class SynchronousProgress : IProgress<ScriptBuildOutputLine>
{
	private readonly List<ScriptBuildOutputLine> _lines;

	public SynchronousProgress(List<ScriptBuildOutputLine> lines)
		=> _lines = lines;

	public void Report(ScriptBuildOutputLine value)
		=> _lines.Add(value);
}

internal sealed class ExternalCompilerDirectories : IDisposable
{
	private ExternalCompilerDirectories(string root)
	{
		Root = root;

		string application = Path.Combine(root, "Application");

		EngineFolder = Path.Combine(root, "Engine");
		ScriptFolder = Path.Combine(root, "Script");
		Paths = new IrisScriptCompilerPaths(application);

		Directory.CreateDirectory(EngineFolder);
		Directory.CreateDirectory(ScriptFolder);
		Directory.CreateDirectory(Paths.VGEScriptDirectory);
		Directory.CreateDirectory(Paths.VGEDirectory);

		// The settings file of NG Center ships with the install; the set-up before a build writes the path into it.
		File.WriteAllBytes(Path.Combine(Paths.InternalNGCDirectory, "center_settings.bin"), new byte[3076]);
		File.WriteAllText(Path.Combine(ScriptFolder, "Script.txt"), "script content");

		var profile = new ScriptEngineProfile(new("test"), [new LanguageBinding(IrisScriptIds.Language, ".", ["*.txt"], [])], [], [], [], null);

		Workspace = new ScriptWorkspace(root, ScriptFolder, EngineFolder, profile, new ScriptResourceLocator(application));
	}

	public string Root { get; }

	public string EngineFolder { get; }

	public string ScriptFolder { get; }

	public IrisScriptCompilerPaths Paths { get; }

	public ScriptWorkspace Workspace { get; }

	/// <summary>Makes a workspace of the same project that has a plugins folder, as a project of an engine with plugins does.</summary>
	/// <param name="pluginsFolder">The plugins folder.</param>
	/// <returns>The workspace.</returns>
	public ScriptWorkspace CreateWorkspace(string? pluginsFolder)
		=> new(Root, ScriptFolder, EngineFolder, Workspace.Profile, Workspace.Resources) { PluginsFolder = pluginsFolder };

	// The library registration check runs the registration program first when the system files are missing; the tests answer that call alike.
	public FakeProcessRunner CreateRunner(Func<ProcessRunRequest, ProcessRunResult> run)
		=> new(request => request.FileName == Paths.LibraryRegistrationExecutable ? new ProcessRunResult { Outcome = ProcessRunOutcome.Exited } : run(request));

	public static ExternalCompilerDirectories Create()
		=> new(Path.Combine(Path.GetTempPath(), "ExternalCompilerBuilderTests_" + Guid.NewGuid().ToString("N")));

	public void Dispose()
	{
		if (Directory.Exists(Root))
			Directory.Delete(Root, recursive: true);
	}
}

internal sealed class FakeProcessRunner : IProcessRunner
{
	private readonly Func<ProcessRunRequest, ProcessRunResult> _run;

	public FakeProcessRunner(Func<ProcessRunRequest, ProcessRunResult> run)
		=> _run = run;

	public bool RunCalled { get; private set; }

	public ProcessRunResult Run(ProcessRunRequest request, CancellationToken cancellationToken = default)
	{
		RunCalled = true;

		return _run(request);
	}

	public Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken cancellationToken = default)
		=> Task.FromResult(Run(request, cancellationToken));
}
