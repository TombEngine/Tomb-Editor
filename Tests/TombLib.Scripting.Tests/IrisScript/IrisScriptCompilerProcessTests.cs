using Nickelony.Toolkit.Subprocess;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using TombLib.Scripting.IrisScript.Compilers;

namespace TombLib.Scripting.Tests;

[TestClass]
public class IrisScriptCompilerProcessTests
{
	static IrisScriptCompilerProcessTests()
	{
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
	}

	[TestMethod]
	public void NGCompiler_StartFailure_PropagatesWithoutLaunchingARealProcess()
	{
		using var directories = CompilerDirectories.Create();

		Assert.ThrowsException<InvalidOperationException>(() => NGCompiler.CompileCore(
			directories.InputDirectory,
			directories.OutputDirectory,
			newIncludeMethod: false,
			directories.Paths,
			new FakeProcessRunner(_ => throw new InvalidOperationException("process start failed"))));
	}

	[TestMethod]
	public void NGCompiler_StartFailedResult_ThrowsWithTheStartFailureAsInnerException()
	{
		using var directories = CompilerDirectories.Create();
		var startFailure = new System.ComponentModel.Win32Exception("The system cannot find the file specified.");

		InvalidOperationException exception = Assert.ThrowsException<InvalidOperationException>(() => NGCompiler.CompileCore(
			directories.InputDirectory,
			directories.OutputDirectory,
			newIncludeMethod: false,
			directories.Paths,
			new FakeProcessRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.StartFailed, Exception = startFailure })));

		Assert.AreSame(startFailure, exception.InnerException);
		StringAssert.Contains(exception.Message, startFailure.Message);
	}

	[TestMethod]
	public void NGCompiler_SuccessfulProcess_CopiesCompiledFilesAndCapturesStartInfo()
	{
		using var directories = CompilerDirectories.Create();
		var runner = new FakeProcessRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "LastCompilerLog.txt"), "Compilation complete");
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "English.dat"), "english data");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		bool result = NGCompiler.CompileCore(
			directories.InputDirectory,
			directories.OutputDirectory,
			newIncludeMethod: false,
			directories.Paths,
			runner);

		Assert.IsTrue(result);
		Assert.IsTrue(runner.RunCalled);
		Assert.IsNotNull(runner.LastRequest);
		Assert.AreEqual(directories.Paths.NGCExecutable, runner.LastRequest.FileName);
		Assert.AreEqual("\"" + Path.Combine(directories.Paths.VGEScriptDirectory, "Script.txt") + "\" -Log -NoMsgBox -NoWait -Concise", runner.LastRequest.RawArguments);
		Assert.AreEqual("script data", File.ReadAllText(Path.Combine(directories.OutputDirectory, "Script.dat")));
		Assert.AreEqual("english data", File.ReadAllText(Path.Combine(directories.OutputDirectory, "English.dat")));
	}

	[TestMethod]
	public void NGCompiler_ErrorLog_ReturnsFalseAndStillCopiesCompiledFiles()
	{
		using var directories = CompilerDirectories.Create();
		var runner = new FakeProcessRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "LastCompilerLog.txt"), "ERROR: compiler failure");
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		bool result = NGCompiler.CompileCore(
			directories.InputDirectory,
			directories.OutputDirectory,
			newIncludeMethod: false,
			directories.Paths,
			runner);

		Assert.IsFalse(result);
		Assert.AreEqual("script data", File.ReadAllText(Path.Combine(directories.OutputDirectory, "Script.dat")));
	}

	[TestMethod]
	public void NGCompiler_MissingPrimaryOutput_ReturnsFalseAndDoesNotTreatStaleProjectOutputAsSuccess()
	{
		using var directories = CompilerDirectories.Create();
		File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "stale compiler data");
		File.WriteAllText(Path.Combine(directories.OutputDirectory, "Script.dat"), "stale data");
		var runner = new FakeProcessRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "LastCompilerLog.txt"), "Compilation complete");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		bool result = NGCompiler.CompileCore(
			directories.InputDirectory,
			directories.OutputDirectory,
			newIncludeMethod: false,
			directories.Paths,
			runner);

		Assert.IsFalse(result);
		Assert.AreEqual("stale data", File.ReadAllText(Path.Combine(directories.OutputDirectory, "Script.dat")));
		Assert.IsFalse(File.Exists(Path.Combine(directories.Paths.VGEDirectory, "Script.dat")));
	}

	[TestMethod]
	public void NGCompiler_MissingOptionalEnglishOutput_ReturnsTrueAndCopiesPrimaryOutput()
	{
		using var directories = CompilerDirectories.Create();
		var runner = new FakeProcessRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "LastCompilerLog.txt"), "Compilation complete");
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		bool result = NGCompiler.CompileCore(
			directories.InputDirectory,
			directories.OutputDirectory,
			newIncludeMethod: false,
			directories.Paths,
			runner);

		Assert.IsTrue(result);
		Assert.AreEqual("script data", File.ReadAllText(Path.Combine(directories.OutputDirectory, "Script.dat")));
		Assert.IsFalse(File.Exists(Path.Combine(directories.OutputDirectory, "English.dat")));
	}

	[TestMethod]
	public void NGCompiler_NonAsciiLog_UsesWindows1252()
	{
		using var directories = CompilerDirectories.Create();
		var runner = new FakeProcessRunner(_ =>
		{
			File.WriteAllBytes(
				Path.Combine(directories.Paths.VGEDirectory, "LastCompilerLog.txt"),
				Encoding.GetEncoding(1252).GetBytes("Compilation caf\u00E9"));
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		bool result = NGCompiler.CompileCore(
			directories.InputDirectory,
			directories.OutputDirectory,
			newIncludeMethod: false,
			directories.Paths,
			runner);

		Assert.IsTrue(result);
		Assert.AreEqual("Compilation caf\u00E9", File.ReadAllText(Path.Combine(directories.Paths.VGEDirectory, "LastCompilerLog.txt")));
	}

	private sealed class CompilerDirectories : IDisposable
	{
		private CompilerDirectories(string baseDirectory)
		{
			BaseDirectory = baseDirectory;
			InputDirectory = CreateDirectory("Input");
			OutputDirectory = CreateDirectory("Output");
			Paths = new IrisScriptCompilerPaths(CreateDirectory("Application"));
			File.WriteAllText(Path.Combine(InputDirectory, "Script.txt"), "script content");
			Directory.CreateDirectory(Paths.VGEScriptDirectory);
			Directory.CreateDirectory(Paths.VGEDirectory);

			// The settings file of NG Center ships with the install; the set-up before a build writes the path into it.
			File.WriteAllBytes(Path.Combine(Paths.InternalNGCDirectory, "center_settings.bin"), new byte[3076]);
		}

		public string BaseDirectory { get; }

		public string InputDirectory { get; }

		public string OutputDirectory { get; }

		public IrisScriptCompilerPaths Paths { get; }

		public static CompilerDirectories Create()
			=> new(Path.Combine(Path.GetTempPath(), "IrisScriptCompilerProcessTests_" + Guid.NewGuid().ToString("N")));

		private string CreateDirectory(string name)
		{
			string path = Path.Combine(BaseDirectory, name);
			Directory.CreateDirectory(path);
			return path;
		}

		public void Dispose()
		{
			if (Directory.Exists(BaseDirectory))
				Directory.Delete(BaseDirectory, recursive: true);
		}
	}

	private sealed class FakeProcessRunner : IProcessRunner
	{
		private readonly Func<ProcessRunRequest, ProcessRunResult> _run;

		public FakeProcessRunner(Func<ProcessRunRequest, ProcessRunResult> run)
			=> _run = run;

		public ProcessRunRequest? LastRequest { get; private set; }

		public bool RunCalled { get; private set; }

		public ProcessRunResult Run(ProcessRunRequest request, CancellationToken cancellationToken = default)
			=> RunAsync(request, cancellationToken).GetAwaiter().GetResult();

		public Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken cancellationToken = default)
		{
			RunCalled = true;
			LastRequest = request;
			return Task.FromResult(_run(request));
		}
	}
}
