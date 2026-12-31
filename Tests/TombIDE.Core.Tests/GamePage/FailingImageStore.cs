using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// The store of the slots, whose read of a slot fails with an exception that no check of the page expects (a decoder that has a bug, a malformed file of a kind that nobody thought of).
/// It can instead read as the real store does, and fail the check of a file, and change the state that it reads.
/// </summary>
internal sealed class FailingImageStore(IImageSlotStore inner, Exception? failure = null) : IImageSlotStore
{
	/// <summary>Gets the exception that the check of a file ends with, or <see langword="null"/> for the real check.</summary>
	public Exception? CheckFailure { get; init; }

	/// <summary>Gets the change of a state that was read, or <see langword="null"/> for the state as it is.</summary>
	public Func<ImageSlotState, ImageSlotState>? ChangeRead { get; init; }

	public async Task<ImageSlotState> ReadAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default)
	{
		if (failure is not null)
			throw failure;

		ImageSlotState state = await inner.ReadAsync(currentProject, slot, cancellationToken);

		return ChangeRead?.Invoke(state) ?? state;
	}

	public Task<ScriptLocation?> FindScriptLocationAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default)
		=> inner.FindScriptLocationAsync(currentProject, slot, cancellationToken);

	public Task<DecodedImage?> LoadPictureAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default)
		=> inner.LoadPictureAsync(currentProject, slot, cancellationToken);

	public Task<DecodedImage?> LoadVersionAsync(ImageVersion version, CancellationToken cancellationToken = default)
		=> inner.LoadVersionAsync(version, cancellationToken);

	public Task<ImageCandidate> CheckAsync(Func<Project> currentProject, ImageSlot slot, string file, CancellationToken cancellationToken = default)
		=> CheckFailure is { } checkFailure ? Task.FromException<ImageCandidate>(checkFailure) : inner.CheckAsync(currentProject, slot, file, cancellationToken);

	public Task<ImageCandidate> CheckVersionAsync(Func<Project> currentProject, ImageSlot slot, ScreenShape shape, string file, CancellationToken cancellationToken = default)
		=> inner.CheckVersionAsync(currentProject, slot, shape, file, cancellationToken);

	public Task<ImageChange> UseAsync(Func<Project> currentProject, ImageSlot slot, ImageCandidate candidate, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default)
		=> inner.UseAsync(currentProject, slot, candidate, scripts, cancellationToken);

	public Task<ImageChange> UseBlankAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default)
		=> inner.UseBlankAsync(currentProject, slot, cancellationToken);

	public Task<ImageChange> ResetAsync(Func<Project> currentProject, ImageSlot slot, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default)
		=> inner.ResetAsync(currentProject, slot, scripts, cancellationToken);

	public Task<ImageChange?> RemoveAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default)
		=> inner.RemoveAsync(currentProject, slot, cancellationToken);

	public Task<ImageChange> AddVersionAsync(Func<Project> currentProject, ImageSlot slot, ScreenShape shape, ImageCandidate candidate, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default)
		=> inner.AddVersionAsync(currentProject, slot, shape, candidate, scripts, cancellationToken);

	public Task<ImageChange?> RemoveVersionAsync(Func<Project> currentProject, ImageSlot slot, ScreenShape shape, CancellationToken cancellationToken = default)
		=> inner.RemoveVersionAsync(currentProject, slot, shape, cancellationToken);

	public Task UndoAsync(Func<Project> currentProject, ImageChange change, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default)
		=> inner.UndoAsync(currentProject, change, scripts, cancellationToken);
}

/// <summary>The service of the icon, whose read fails with an exception that no check of the page expects.</summary>
internal sealed class FailingIconService(ILauncherIconService inner, Exception failure) : ILauncherIconService
{
	public Task<LauncherIconState> ReadAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> Task.FromException<LauncherIconState>(failure);

	public Task<LauncherIconCandidate> CheckAsync(string file, CancellationToken cancellationToken = default)
		=> inner.CheckAsync(file, cancellationToken);

	public Task<LauncherIconChange> UseAsync(Func<Project> currentProject, LauncherIconCandidate candidate, CancellationToken cancellationToken = default)
		=> inner.UseAsync(currentProject, candidate, cancellationToken);

	public Task<LauncherIconChange> ResetAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> inner.ResetAsync(currentProject, cancellationToken);

	public Task<LauncherIconChange> AddMissingSizesAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> inner.AddMissingSizesAsync(currentProject, cancellationToken);

	public Task UndoAsync(Func<Project> currentProject, LauncherIconChange change, CancellationToken cancellationToken = default)
		=> inner.UndoAsync(currentProject, change, cancellationToken);
}

/// <summary>The store of splash.xml, whose read fails with an exception that no check of the page expects.</summary>
internal sealed class FailingSplashStore(ISplashSettingsStore inner, Exception failure) : ISplashSettingsStore
{
	public string? FindFile(Project project)
		=> inner.FindFile(project);

	public Task<SplashSettingsRead> ReadAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> Task.FromException<SplashSettingsRead>(failure);

	public Task<SplashWriteResult> WriteAsync(Func<Project> currentProject, SplashSettings settings, CancellationToken cancellationToken = default)
		=> inner.WriteAsync(currentProject, settings, cancellationToken);
}

/// <summary>
/// The store of splash.xml that can hold the next write until the test lets it go, and make it fail, and that counts its reads: the tests of the writes that overlap other work of the page.
/// </summary>
internal sealed class GatedSplashStore(ISplashSettingsStore inner) : ISplashSettingsStore
{
	private TaskCompletionSource? _gate;
	private TaskCompletionSource? _held;
	private Exception? _failure;
	private int _reads;
	private int _writesStarted;

	/// <summary>Gets how many times the settings were read.</summary>
	public int Reads => Volatile.Read(ref _reads);

	/// <summary>Gets how many writes were asked for.</summary>
	public int WritesStarted => Volatile.Read(ref _writesStarted);

	/// <summary>Holds the next write until <see cref="Release"/>; the write then fails with <paramref name="failure"/> when there is one, and is made when there is none.</summary>
	public void HoldNextWrite(Exception? failure = null)
	{
		_gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		_held = _gate;
		_failure = failure;
	}

	/// <summary>Lets the held write go on.</summary>
	public void Release()
		=> _held?.TrySetResult();

	public string? FindFile(Project project)
		=> inner.FindFile(project);

	public Task<SplashSettingsRead> ReadAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
	{
		_ = Interlocked.Increment(ref _reads);

		return inner.ReadAsync(currentProject, cancellationToken);
	}

	public async Task<SplashWriteResult> WriteAsync(Func<Project> currentProject, SplashSettings settings, CancellationToken cancellationToken = default)
	{
		_ = Interlocked.Increment(ref _writesStarted);

		TaskCompletionSource? gate = _gate;
		Exception? failure = _failure;

		_gate = null;
		_failure = null;

		if (gate is not null)
			await gate.Task;

		if (failure is not null)
			throw failure;

		return await inner.WriteAsync(currentProject, settings, cancellationToken);
	}
}
