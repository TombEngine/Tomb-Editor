using Nickelony.Toolkit.AtomicFiles;
using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.NativeIcons;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Game;

/// <summary>
/// An icon that the user chose for the launcher, checked before the launcher is touched (plan step 8.2c, rules U05): the images of the .ico file, and the sizes that Windows needs and that
/// the file lacks. The file of the user is only read; a fix makes the missing images in memory.
/// </summary>
public sealed class LauncherIconCandidate
{
	private LauncherIconCandidate(string sourceName, IconImageSet? icon)
	{
		SourceName = sourceName;
		Icon = icon;

		if (icon is null)
		{
			Images = [];
			Problems = [];

			return;
		}

		Images = LauncherIconService.Describe(icon);
		Problems = LauncherIconService.FindProblems(icon);
	}

	/// <summary>The name of the file of the user.</summary>
	public string SourceName { get; }

	/// <summary>The images of the icon that is written, or <see langword="null"/> when the file is not an icon.</summary>
	internal IconImageSet? Icon { get; }

	/// <summary>The images, the largest first.</summary>
	public IReadOnlyList<LauncherIconImage> Images { get; }

	/// <summary>The sizes that the icon needs and lacks.</summary>
	public IReadOnlyList<LauncherIconProblem> Problems { get; }

	/// <summary>Whether the file is not an icon that can be read.</summary>
	public bool IsUnreadable => Icon is null;

	/// <summary>Whether the icon can be written as it is: it is readable and has every size.</summary>
	public bool IsReady => Icon is not null && Problems.Count == 0;

	/// <summary>Whether a fix is offered: a size is missing and an image that is larger can give it.</summary>
	public bool CanAddMissingSizes => Problems.Any(static problem => problem.CanFix);

	/// <summary>
	/// Makes the file of a user into a candidate.
	/// </summary>
	/// <param name="sourceName">The name of the file.</param>
	/// <param name="bytes">The content of the .ico file.</param>
	/// <returns>The candidate; an unreadable one when the file is not an icon.</returns>
	public static LauncherIconCandidate Create(string sourceName, ReadOnlySpan<byte> bytes)
	{
		try
		{
			return new LauncherIconCandidate(sourceName, IcoCodec.Decode(bytes));
		}
		catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
		{
			return new LauncherIconCandidate(sourceName, null);
		}
	}

	/// <summary>
	/// Makes the candidate of an icon that is in memory (the icon that a launcher has).
	/// </summary>
	internal static LauncherIconCandidate FromIcon(string sourceName, IconImageSet icon)
		=> new(sourceName, icon);

	/// <summary>
	/// Makes the sizes that are missing from the images that are larger ("Add 32 and 16 px"): they are made from the 256 pixel image when there is one. Nothing is made larger than the
	/// image it comes from, so a missing 256 pixel image stays a problem without a fix.
	/// </summary>
	/// <returns>The candidate with the images added; the same candidate when nothing could be made.</returns>
	public LauncherIconCandidate AddMissingSizes()
	{
		if (Icon is not { } icon || !CanAddMissingSizes)
			return this;

		int[] sizes = [.. Problems.Where(static problem => problem.CanFix).Select(static problem => problem.Size)];
		IconResizeResult made = icon.ResizeTo(sizes, allowUpscaling: false);

		if (made.Icon is not { } produced)
			return this;

		var images = new List<IconImage>(icon);

		foreach (IconImage image in produced)
		{
			// The largest size is a PNG and the smaller ones are bitmaps, which every reader of icons handles.
			RasterImage pixels = image.Decode();

			images.Add(image.Width >= LauncherIconSizes.Largest ? IconImage.FromPng(pixels) : IconImage.FromBitmap(pixels));
		}

		return new LauncherIconCandidate(SourceName, new IconImageSet(images));
	}
}

/// <summary>
/// What a change of the icon of a launcher did, with what takes it back.
/// </summary>
/// <param name="LauncherFile">The full path of the launcher that was changed.</param>
/// <param name="Undo">Takes the change back.</param>
public sealed record LauncherIconChange(string LauncherFile, LauncherIconUndo Undo);

/// <summary>
/// Takes a change of the icon of a launcher back (decision Q3).
/// </summary>
/// <remarks>
/// A launcher that had an icon gets its old images back, so that a launcher that was updated meanwhile keeps its new version. A launcher that had none has no images to put back, and what
/// comes back is the program as it was: that is the launcher of before the change, so it is brought back only while the file is the one that the change wrote (a hash of it is kept). A launcher
/// that an engine update replaced since is never overwritten by its old version.
/// </remarks>
public sealed class LauncherIconUndo
{
	private readonly IconImageSet? _previous;
	private readonly byte[]? _previousProgram;
	private readonly byte[] _writtenHash;

	internal LauncherIconUndo(IconImageSet? previous, byte[] previousProgram, byte[] writtenProgram)
	{
		_previous = previous;
		_previousProgram = previous is null ? previousProgram : null;
		_writtenHash = SHA256.HashData(writtenProgram);
	}

	/// <summary>Whether the change was taken back already.</summary>
	public bool IsDone { get; private set; }

	/// <summary>
	/// Takes the change back.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now, so that a rename of the project or of the launcher since the change is followed.</param>
	/// <param name="cancellationToken">A token that cancels the undo before the launcher is written.</param>
	/// <returns>A task that is complete when the change is taken back.</returns>
	/// <exception cref="LauncherIconException">The launcher cannot be written, or it had no icon before the change and is not the file that the change wrote (<see cref="LauncherIconFailure.ChangedSince"/>).</exception>
	public async Task UndoAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
	{
		if (IsDone)
			return;

		Project project = currentProject();
		string launcher = project.FindProjectLauncher() ?? throw new LauncherIconException(LauncherIconFailure.NoLauncher, "The project has no launcher.");

		await Task.Run(
			() =>
			{
				byte[] current = LauncherIconService.ReadProgram(launcher);

				// The program of before the change is the old launcher: it is written back only over the launcher that the change wrote, and never over one that an update put there since.
				if (_previousProgram is not null && !SHA256.HashData(current).AsSpan().SequenceEqual(_writtenHash))
					throw new LauncherIconException(LauncherIconFailure.ChangedSince, "The launcher " + launcher + " is not the file that the change wrote.");

				byte[] program = _previousProgram ?? LauncherIconService.Replace(current, _previous ?? throw new InvalidOperationException());

				LauncherIconService.Write(launcher, program);
			},
			cancellationToken).ConfigureAwait(false);

		IsDone = true;
	}
}

/// <summary>
/// Reads and changes the icon of the launcher of a project.
/// </summary>
public interface ILauncherIconService
{
	/// <summary>
	/// Reads the icon of the launcher.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The images, the sizes that are missing, and whether the icon is the default one.</returns>
	Task<LauncherIconState> ReadAsync(Func<Project> currentProject, CancellationToken cancellationToken = default);

	/// <summary>
	/// Checks an .ico file that the user chose.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>The candidate.</returns>
	Task<LauncherIconCandidate> CheckAsync(string file, CancellationToken cancellationToken = default);

	/// <summary>
	/// Writes an icon that has every size into the launcher.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="candidate">The icon; it is ready.</param>
	/// <param name="cancellationToken">A token that cancels the change before it starts to write.</param>
	/// <returns>What was changed, with its undo.</returns>
	/// <exception cref="LauncherIconException">The launcher is not changed.</exception>
	Task<LauncherIconChange> UseAsync(Func<Project> currentProject, LauncherIconCandidate candidate, CancellationToken cancellationToken = default);

	/// <summary>
	/// Writes the default icon of the engine into the launcher.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="cancellationToken">A token that cancels the change before it starts to write.</param>
	/// <returns>What was changed, with its undo.</returns>
	/// <exception cref="LauncherIconException">The launcher is not changed.</exception>
	Task<LauncherIconChange> ResetAsync(Func<Project> currentProject, CancellationToken cancellationToken = default);

	/// <summary>
	/// Makes the sizes that the icon of the launcher lacks from its largest image and writes the icon back ("Add 32 and 16 px" for the icon that the launcher has).
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="cancellationToken">A token that cancels the change before it starts to write.</param>
	/// <returns>What was changed, with its undo.</returns>
	/// <exception cref="LauncherIconException">The launcher is not changed: it is signed, has no icon, is unreadable, or no size can be made.</exception>
	Task<LauncherIconChange> AddMissingSizesAsync(Func<Project> currentProject, CancellationToken cancellationToken = default);

	/// <summary>
	/// Takes a change of the icon back. It waits for its turn like every other write of the launcher, so an undo never runs while the icon is being changed.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="change">The change, from this service.</param>
	/// <param name="cancellationToken">A token that cancels the undo before it starts to write.</param>
	/// <returns>A task that is complete when the change is taken back.</returns>
	/// <exception cref="LauncherIconException">The launcher cannot be written.</exception>
	Task UndoAsync(Func<Project> currentProject, LauncherIconChange change, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="ILauncherIconService"/>
public sealed class LauncherIconService : ILauncherIconService
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly AtomicFileWriter s_writer = new();

	private readonly IdeResources _resources;
	private readonly SemaphoreSlim _gate = new(1, 1);

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="resources">The folders of the program, for the default icons.</param>
	public LauncherIconService(IdeResources resources)
		=> _resources = resources;

	/// <inheritdoc/>
	public Task<LauncherIconState> ReadAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> Task.Run(() => Read(currentProject()), cancellationToken);

	/// <inheritdoc/>
	public Task<LauncherIconCandidate> CheckAsync(string file, CancellationToken cancellationToken = default)
		=> Task.Run(() => LauncherIconCandidate.Create(Path.GetFileName(file), File.ReadAllBytes(file)), cancellationToken);

	/// <inheritdoc/>
	public Task<LauncherIconChange> UseAsync(Func<Project> currentProject, LauncherIconCandidate candidate, CancellationToken cancellationToken = default)
	{
		if (!candidate.IsReady || candidate.Icon is not { } icon)
			throw new LauncherIconException(LauncherIconFailure.NotReady, "The icon is not an icon with every size.");

		return ChangeAsync(currentProject, _ => icon, cancellationToken);
	}

	/// <inheritdoc/>
	public Task<LauncherIconChange> ResetAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> ChangeAsync(currentProject, ReadDefaultIcon, cancellationToken);

	/// <inheritdoc/>
	public Task<LauncherIconChange> AddMissingSizesAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> ChangeAsync(
			currentProject,
			project =>
			{
				string launcher = project.FindProjectLauncher() ?? throw new LauncherIconException(LauncherIconFailure.NoLauncher, "The project has no launcher.");
				IconImageSet icon = TryRead(launcher) ?? throw new LauncherIconException(LauncherIconFailure.NotReady, "The launcher has no icon to add sizes to.");
				LauncherIconCandidate made = LauncherIconCandidate.FromIcon(Path.GetFileName(launcher), icon).AddMissingSizes();

				return made is { IsReady: true, Icon: { } complete } ? complete : throw new LauncherIconException(LauncherIconFailure.NotReady, "The icon of the launcher cannot be completed from its largest image.");
			},
			cancellationToken);

	/// <inheritdoc/>
	public async Task UndoAsync(Func<Project> currentProject, LauncherIconChange change, CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			await change.Undo.UndoAsync(currentProject, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <summary>
	/// Makes the descriptions of the images of an icon.
	/// </summary>
	internal static IReadOnlyList<LauncherIconImage> Describe(IconImageSet icon)
		=> [.. icon.Select(static image => new LauncherIconImage(image.Width, image.Height, image.BitsPerPixel, TryDecode(image))).OrderByDescending(static image => image.Width).ThenByDescending(static image => image.BitsPerPixel)];

	/// <summary>
	/// Finds the sizes that an icon needs and lacks.
	/// </summary>
	internal static IReadOnlyList<LauncherIconProblem> FindProblems(IconImageSet icon)
	{
		int largest = icon.Where(static image => image.Width == image.Height).Select(static image => image.Width).DefaultIfEmpty(0).Max();

		return
		[
			.. LauncherIconSizes.Required
				.Where(size => !icon.Any(image => image.Width == size && image.Height == size))
				.Select(size => new LauncherIconProblem(size, CanFix: largest > size))
		];
	}

	/// <summary>
	/// Puts the images of an icon into a program.
	/// </summary>
	internal static byte[] Replace(byte[] program, IconImageSet icon)
	{
		try
		{
			// The writer refuses a signed program with the same exception as a program with no place for an icon, so the signature is asked about first.
			if (ExecutableIconReader.IsSigned(program))
				throw new LauncherIconException(LauncherIconFailure.Signed, "The launcher is signed, and a new icon would break its signature.");

			return ExecutableIconWriter.Replace(program, icon);
		}
		catch (NotSupportedException exception)
		{
			throw new LauncherIconException(LauncherIconFailure.CannotTakeIcon, "The launcher has no resource section, or no place for a new one, so it cannot take another icon.", exception);
		}
		catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
		{
			throw new LauncherIconException(LauncherIconFailure.Unreadable, "The launcher is not a program that can take an icon.", exception);
		}
	}

	/// <summary>
	/// Writes a program to the place of the launcher, atomically.
	/// </summary>
	internal static void Write(string launcher, byte[] program)
	{
		try
		{
			s_writer.WriteAsync(launcher, program, AtomicWriteOptions.Default, CancellationToken.None).GetAwaiter().GetResult().ThrowIfNotWritten(launcher);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new LauncherIconException(LauncherIconFailure.WriteFailed, "The launcher " + launcher + " could not be written: it may be running.", exception);
		}
	}

	private static IconImageSet? TryRead(string launcher)
	{
		try
		{
			return ExecutableIconReader.Read(launcher) is { Count: > 0 } icon ? icon : null;
		}
		catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
		{
			s_logger.Warn(exception, "The icon of the launcher {0} cannot be read.", launcher);

			return null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new LauncherIconException(LauncherIconFailure.Unreadable, "The launcher " + launcher + " cannot be read.", exception);
		}
	}

	// The icon that the bytes already read hold, so that the snapshot for the undo and the bytes that are written come from one read of the file.
	private static IconImageSet? TryRead(string launcher, byte[] program)
	{
		try
		{
			return ExecutableIconReader.Read(program) is { Count: > 0 } icon ? icon : null;
		}
		catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
		{
			s_logger.Warn(exception, "The icon of the launcher {0} cannot be read.", launcher);

			return null;
		}
	}

	private static RasterImage? TryDecode(IconImage image)
	{
		try
		{
			return image.Decode();
		}
		catch (Exception exception) when (exception is InvalidDataException or NotSupportedException or ArgumentException)
		{
			return null;
		}
	}

	// A program that is not a PE image is not signed, and the icon read that follows reports it as unreadable.
	private static bool IsSigned(byte[] program)
	{
		try
		{
			return ExecutableIconReader.IsSigned(program);
		}
		catch (InvalidDataException)
		{
			return false;
		}
	}

	private LauncherIconState Read(Project project)
	{
		if (project.FindProjectLauncher() is not { } launcher)
			return LauncherIconState.None;

		byte[] program;

		try
		{
			program = File.ReadAllBytes(launcher);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return new LauncherIconState(LauncherIconStatus.Unreadable, launcher, [], [], false, false);
		}

		bool signed = IsSigned(program);
		IconImageSet? icon;

		try
		{
			icon = ExecutableIconReader.Read(program) is { Count: > 0 } read ? read : null;
		}
		catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
		{
			s_logger.Warn(exception, "The icon of the launcher {0} cannot be read.", launcher);

			return new LauncherIconState(LauncherIconStatus.Unreadable, launcher, [], [], false, signed);
		}

		if (icon is null)
			return new LauncherIconState(LauncherIconStatus.NoIcon, launcher, [], [.. LauncherIconSizes.Required.Select(static size => new LauncherIconProblem(size, false))], false, signed);

		return new LauncherIconState(LauncherIconStatus.Ready, launcher, Describe(icon), FindProblems(icon), IsDefault(project, icon), signed);
	}

	private bool IsDefault(Project project, IconImageSet icon)
	{
		try
		{
			IconImageSet? defaults = ReadDefaultIcon(project);

			return defaults is not null && SameImages(icon, defaults);
		}
		catch (LauncherIconException)
		{
			return false;
		}
	}

	private static bool SameImages(IconImageSet first, IconImageSet second)
	{
		if (first.Count != second.Count)
			return false;

		string[] left = [.. first.Select(Key).Order(StringComparer.Ordinal)];
		string[] right = [.. second.Select(Key).Order(StringComparer.Ordinal)];

		return left.SequenceEqual(right, StringComparer.Ordinal);

		static string Key(IconImage image)
			=> image.Width + "x" + image.Height + ":" + Convert.ToHexString(image.Data.Span);
	}

	private IconImageSet ReadDefaultIcon(Project project)
	{
		string file = ImageSlotFiles.Join(_resources.TemplatesDirectory, project.Engine.Install.LauncherIcon);

		if (!File.Exists(file))
			throw new LauncherIconException(LauncherIconFailure.DefaultMissing, "The default icon of the engine is not in the templates of the IDE.");

		try
		{
			return IcoCodec.Decode(File.ReadAllBytes(file));
		}
		catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
		{
			throw new LauncherIconException(LauncherIconFailure.DefaultMissing, "The default icon of the engine cannot be read.", exception);
		}
	}

	private async Task<LauncherIconChange> ChangeAsync(Func<Project> currentProject, Func<Project, IconImageSet> makeIcon, CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			cancellationToken.ThrowIfCancellationRequested();

			return await Task.Run(
				() =>
				{
					// The project is asked for when the write has its turn, not when the caller decided, which follows a rename that came between.
					Project project = currentProject();
					string launcher = project.FindProjectLauncher() ?? throw new LauncherIconException(LauncherIconFailure.NoLauncher, "The project has no launcher.");
					IconImageSet icon = makeIcon(project);
					byte[] program = ReadProgram(launcher);
					IconImageSet? previous = TryRead(launcher, program);

					byte[] written = Replace(program, icon);

					Write(launcher, written);

					return new LauncherIconChange(launcher, new LauncherIconUndo(previous, program, written));
				},
				cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	internal static byte[] ReadProgram(string launcher)
	{
		try
		{
			return File.ReadAllBytes(launcher);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new LauncherIconException(LauncherIconFailure.Unreadable, "The launcher " + launcher + " cannot be read.", exception);
		}
	}
}
