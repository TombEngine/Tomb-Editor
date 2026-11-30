using Nickelony.Toolkit.AtomicFiles;
using Nickelony.Toolkit.NativeIcons;
using NLog;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Game;

/// <summary>
/// Reads and changes the pictures of the game that the Game page shows (plan step 8.2b, the slots of <see cref="EngineDefinition.Images"/>). Every operation takes a function for the
/// project as it is now (the rule of the phase 5 checkpoint): the files are looked for where the project is when the operation writes, so a rename of the project meanwhile does not send a
/// write to the old folder. A picture is checked before anything is written; nothing the user chose is changed (a fix makes a new picture); every write is atomic; what is removed goes to
/// the recycle bin; and each change comes with its undo.
/// </summary>
public interface IImageSlotStore
{
	/// <summary>
	/// Reads what a slot holds in the project.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The state of the slot.</returns>
	Task<ImageSlotState> ReadAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default);

	/// <summary>
	/// Finds where the link of a slot to its script goes, from the text of the script as it is on disk now.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The place; <see langword="null"/> when the slot has no link or the script is not there.</returns>
	Task<ScriptLocation?> FindScriptLocationAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads the picture of a slot into pixels.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The picture, or <see langword="null"/> when the slot has none or it cannot be read.</returns>
	Task<DecodedImage?> LoadPictureAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads a version of the picture of a slot into pixels.
	/// </summary>
	/// <param name="version">The version, from the state of the slot.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The picture, or <see langword="null"/> when it cannot be read.</returns>
	Task<DecodedImage?> LoadVersionAsync(ImageVersion version, CancellationToken cancellationToken = default);

	/// <summary>
	/// Checks a file that the user chose for a slot, before anything is written.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="file">The file of the user.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>The candidate; one that is unreadable when the file is no picture.</returns>
	Task<ImageCandidate> CheckAsync(Func<Project> currentProject, ImageSlot slot, string file, CancellationToken cancellationToken = default);

	/// <summary>
	/// Checks a file that the user chose for the version of the picture of a slot for a shape of screen.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="shape">The shape.</param>
	/// <param name="file">The file of the user.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>The candidate.</returns>
	Task<ImageCandidate> CheckVersionAsync(Func<Project> currentProject, ImageSlot slot, ScreenShape shape, string file, CancellationToken cancellationToken = default);

	/// <summary>
	/// Writes a picture that has no problem into the slot.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="candidate">The picture; it was checked for this slot and has no problem (apply its fixes first).</param>
	/// <param name="scripts">Changes the name in the script when the picture has another type than the one that the script names.</param>
	/// <param name="cancellationToken">A token that cancels the change before it starts to write.</param>
	/// <returns>What was done, with its undo.</returns>
	/// <exception cref="ImageSlotException">The change cannot be made; the files are as they were.</exception>
	Task<ImageChange> UseAsync(Func<Project> currentProject, ImageSlot slot, ImageCandidate candidate, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default);

	/// <summary>
	/// Writes the blank of a slot: a black screen, or no logo.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot, which has a blank.</param>
	/// <param name="cancellationToken">A token that cancels the change before it starts to write.</param>
	/// <returns>What was done, with its undo.</returns>
	/// <exception cref="ImageSlotException">The slot has no blank, or the file cannot be written.</exception>
	Task<ImageChange> UseBlankAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default);

	/// <summary>
	/// Brings back the picture of the engine's package, and the name that the script gives it.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot, which has a picture in the package.</param>
	/// <param name="scripts">Changes the name in the script.</param>
	/// <param name="cancellationToken">A token that cancels the change before it starts to write.</param>
	/// <returns>What was done, with its undo.</returns>
	/// <exception cref="ImageSlotException">The change cannot be made; the files are as they were.</exception>
	Task<ImageChange> ResetAsync(Func<Project> currentProject, ImageSlot slot, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default);

	/// <summary>
	/// Removes the picture of a slot that has a file of its own (the file goes to the recycle bin).
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="cancellationToken">A token that cancels the change before it starts.</param>
	/// <returns>What was done, with its undo; <see langword="null"/> when there was no picture.</returns>
	/// <exception cref="ImageSlotException">The file cannot be removed.</exception>
	Task<ImageChange?> RemoveAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default);

	/// <summary>
	/// Writes a version of the picture for a shape of screen next to the picture, under its file name; a version that is there is replaced.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="shape">The shape.</param>
	/// <param name="candidate">The picture, made by <see cref="CheckVersionAsync"/> and without problems.</param>
	/// <param name="scripts">Changes the name in the script when the picture and its versions are saved as PNG files.</param>
	/// <param name="cancellationToken">A token that cancels the change before it starts to write.</param>
	/// <returns>What was done, with its undo.</returns>
	/// <exception cref="ImageSlotException">The change cannot be made; the files are as they were.</exception>
	Task<ImageChange> AddVersionAsync(Func<Project> currentProject, ImageSlot slot, ScreenShape shape, ImageCandidate candidate, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default);

	/// <summary>
	/// Removes the version of the picture for a shape of screen (the file goes to the recycle bin).
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="shape">The shape.</param>
	/// <param name="cancellationToken">A token that cancels the change before it starts.</param>
	/// <returns>What was done, with its undo; <see langword="null"/> when there was no such version.</returns>
	/// <exception cref="ImageSlotException">The file cannot be removed.</exception>
	Task<ImageChange?> RemoveVersionAsync(Func<Project> currentProject, ImageSlot slot, ScreenShape shape, CancellationToken cancellationToken = default);

	/// <summary>
	/// Takes a change back. It waits for its turn like every other write of the store, so an undo never runs while another change of a slot is being written.
	/// </summary>
	/// <param name="currentProject">Gives the project as it is now.</param>
	/// <param name="change">The change, from the store.</param>
	/// <param name="scripts">Changes the name in the script.</param>
	/// <param name="cancellationToken">A token that cancels the undo before it starts to write.</param>
	/// <returns>A task that is complete when the change is taken back.</returns>
	/// <exception cref="ImageSlotException">The script does not name the picture that the change gave it any more, or a file cannot be put back; the files that could not be put back are still held by the undo.</exception>
	Task UndoAsync(Func<Project> currentProject, ImageChange change, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IImageSlotStore"/>
public sealed class ImageSlotStore : IImageSlotStore
{
	private const int MaxCachedInfos = 128;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly AtomicFileWriter s_writer = new();

	private readonly IdeResources _resources;
	private readonly IFolderRecycler _recycler;
	private readonly IImageDecoder _decoder;
	private readonly SemaphoreSlim _gate = new(1, 1);
	private readonly ConcurrentDictionary<(string Path, long Length, long Ticks), ImageInfo?> _infoCache = new();

	/// <summary>Gets how many looks at the versions of pictures the store keeps, for the tests.</summary>
	internal int CachedInfoCount => _infoCache.Count;

	/// <summary>
	/// Creates the store.
	/// </summary>
	/// <param name="resources">The folders of the program, for the pictures of the engine packages.</param>
	/// <param name="recycler">Moves a file into the recycle bin.</param>
	public ImageSlotStore(IdeResources resources, IFolderRecycler recycler)
		: this(resources, recycler, new ImageDecoder())
	{ }

	/// <summary>
	/// Creates the store with a decoder of its own.
	/// </summary>
	/// <param name="resources">The folders of the program, for the pictures of the engine packages.</param>
	/// <param name="recycler">Moves a file into the recycle bin.</param>
	/// <param name="decoder">Reads the pictures.</param>
	public ImageSlotStore(IdeResources resources, IFolderRecycler recycler, IImageDecoder decoder)
	{
		_resources = resources;
		_recycler = recycler;
		_decoder = decoder;
	}

	/// <inheritdoc/>
	public Task<ImageSlotState> ReadAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default)
		=> Task.Run(() => ReadState(ImageSlotFiles.Resolve(currentProject(), slot)), cancellationToken);

	/// <inheritdoc/>
	public Task<ScriptLocation?> FindScriptLocationAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default)
		=> Task.Run(() => ImageSlotFiles.Resolve(currentProject(), slot).FindScriptLocation(), cancellationToken);

	/// <inheritdoc/>
	public Task<DecodedImage?> LoadPictureAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default)
		=> Task.Run(() => LoadPicture(ImageSlotFiles.Resolve(currentProject(), slot)), cancellationToken);

	/// <inheritdoc/>
	public Task<DecodedImage?> LoadVersionAsync(ImageVersion version, CancellationToken cancellationToken = default)
		=> Task.Run(() => TryDecode(version.Path), cancellationToken);

	/// <inheritdoc/>
	public Task<ImageCandidate> CheckAsync(Func<Project> currentProject, ImageSlot slot, string file, CancellationToken cancellationToken = default)
	{
		return Task.Run(
			() =>
			{
				// The versions of the picture follow it to its new type, so their types are part of the check.
				ImageSlotFiles files = ImageSlotFiles.Resolve(currentProject(), slot);
				ImageCheckContext context = files.FindVersions() is { Count: > 0 } versions ? new ImageCheckContext(VersionExtensions: [.. versions.Select(static version => Path.GetExtension(version.Path)).Distinct(StringComparer.OrdinalIgnoreCase)]) : ImageCheckContext.None;

				return ImageCandidate.Create(slot, Path.GetFileName(file), File.ReadAllBytes(file), _decoder, context);
			},
			cancellationToken);
	}

	/// <inheritdoc/>
	public Task<ImageCandidate> CheckVersionAsync(Func<Project> currentProject, ImageSlot slot, ScreenShape shape, string file, CancellationToken cancellationToken = default)
	{
		return Task.Run(
			() =>
			{
				ImageSlotFiles files = ImageSlotFiles.Resolve(currentProject(), slot);
				string? mainExtension = files.PictureFile is { } picture ? Path.GetExtension(picture).ToLowerInvariant() : null;

				return ImageCandidate.Create(slot, Path.GetFileName(file), File.ReadAllBytes(file), _decoder, new ImageCheckContext(VersionShape: shape, MainExtension: mainExtension));
			},
			cancellationToken);
	}

	/// <inheritdoc/>
	public Task<ImageChange> UseAsync(Func<Project> currentProject, ImageSlot slot, ImageCandidate candidate, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default)
	{
		if (!candidate.IsReady)
			throw new ImageSlotException(ImageSlotProblem.PictureHasProblems, "The picture has problems that are not fixed.");

		return RunAsync(
			currentProject,
			slot,
			scripts,
			(project, files, undo) => PrepareUse(project, files, candidate, undo),
			cancellationToken);
	}

	/// <inheritdoc/>
	public Task<ImageChange> UseBlankAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default)
	{
		if (slot.Blank == BlankKind.None)
			throw new ImageSlotException(ImageSlotProblem.NotAvailable, "The slot " + slot.Id + " has no blank.");

		return RunAsync(
			currentProject,
			slot,
			NoReferenceChanges.Instance,
			(project, files, undo) =>
			{
				string target = files.FixedFile ?? throw new ImageSlotException(ImageSlotProblem.NotAvailable, "The blank of the slot " + slot.Id + " has no file.");

				Write(project, target, BlankBytes(slot), undo);

				return new PendingChange(ImageChangeKind.BlankUsed, target, null, null);
			},
			cancellationToken);
	}

	/// <inheritdoc/>
	public Task<ImageChange> ResetAsync(Func<Project> currentProject, ImageSlot slot, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default)
	{
		if (slot.Default is null)
			throw new ImageSlotException(ImageSlotProblem.NotAvailable, "The slot " + slot.Id + " has no picture in the package.");

		return RunAsync(currentProject, slot, scripts, (project, files, undo) => PrepareReset(project, files, undo), cancellationToken);
	}

	/// <inheritdoc/>
	public async Task<ImageChange?> RemoveAsync(Func<Project> currentProject, ImageSlot slot, CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			return await Task.Run(
				() =>
				{
					Project project = currentProject();
					ImageSlotFiles files = ImageSlotFiles.Resolve(project, slot);

					if (files.FixedFile is not { } target || files.PictureFile is null)
						return null;

					var undo = new ImageSlotUndo();

					Remove(project, target, undo);

					return new ImageChange(ImageChangeKind.PictureRemoved, RelativeToEngine(project, target), null, undo);
				},
				cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <inheritdoc/>
	public async Task<ImageChange> AddVersionAsync(Func<Project> currentProject, ImageSlot slot, ScreenShape shape, ImageCandidate candidate, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default)
	{
		if (!candidate.IsReady)
			throw new ImageSlotException(ImageSlotProblem.PictureHasProblems, "The picture has problems that are not fixed.");

		return await RunAsync(currentProject, slot, scripts, (project, files, undo) => PrepareVersion(project, files, shape, candidate, undo), cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public async Task<ImageChange?> RemoveVersionAsync(Func<Project> currentProject, ImageSlot slot, ScreenShape shape, CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			return await Task.Run(
				() =>
				{
					Project project = currentProject();
					ImageSlotFiles files = ImageSlotFiles.Resolve(project, slot);

					if (files.FindVersions().FirstOrDefault(version => version.Shape == shape) is not { } version)
						return null;

					var undo = new ImageSlotUndo();

					Remove(project, version.Path, undo);

					return new ImageChange(ImageChangeKind.VersionRemoved, RelativeToEngine(project, version.Path), files.ReferenceName, undo);
				},
				cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	/// <inheritdoc/>
	public async Task UndoAsync(Func<Project> currentProject, ImageChange change, IScriptReferenceChanger scripts, CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			await change.Undo.UndoAsync(currentProject, scripts, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	// The common shape of a change: the gate, the project asked again at the write, the files written (and rolled back when something fails), and then the script.
	private async Task<ImageChange> RunAsync(Func<Project> currentProject, ImageSlot slot, IScriptReferenceChanger scripts, Func<Project, ImageSlotFiles, ImageSlotUndo, PendingChange> prepare, CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			cancellationToken.ThrowIfCancellationRequested();

			// The project is asked for now that the write has its turn, not when the caller decided, which follows a rename that came between.
			Project project = currentProject();

			// A script that is open with changes that are not saved takes a change of a name into the editor and not onto the disk, where the page and the game read it: nothing is written.
			string? scriptFile = await Task.Run(() => ImageSlotFiles.Resolve(project, slot).ScriptFile, cancellationToken).ConfigureAwait(false);

			if (scriptFile is not null && await scripts.HasUnsavedChangesAsync(scriptFile, cancellationToken).ConfigureAwait(false))
				throw new ImageSlotException(ImageSlotProblem.ScriptUnsaved, "The script " + Path.GetFileName(scriptFile) + " is open with changes that are not saved.") { Detail = Path.GetFileName(scriptFile) };

			var undo = new ImageSlotUndo();

			PendingChange pending;

			try
			{
				pending = await Task.Run(() => prepare(project, ImageSlotFiles.Resolve(project, slot), undo), cancellationToken).ConfigureAwait(false);
			}
			catch
			{
				_ = undo.RestoreFiles(project);

				throw;
			}

			if (pending.Script is { } change)
			{
				bool changed;

				try
				{
					// The files are written now, so the change of the script is not cancelled half way: it is made, or the files are taken back.
					changed = await ChangeScriptAsync(scripts, change, CancellationToken.None).ConfigureAwait(false);
				}
				catch
				{
					_ = undo.RestoreFiles(project);

					throw;
				}

				if (!changed)
				{
					_ = undo.RestoreFiles(project);

					throw new ImageSlotException(ImageSlotProblem.ScriptNotChanged, "The script " + Path.GetFileName(change.File) + " was not changed: it does not name the picture as expected, or has no place for the name.");
				}

				undo.RecordScript(project, change.File, change.Locator, change.OldValue, change.NewValue);
			}

			return new ImageChange(pending.Kind, RelativeToEngine(project, pending.File), pending.ReferenceName, undo);
		}
		finally
		{
			_ = _gate.Release();
		}
	}

	private static async Task<bool> ChangeScriptAsync(IScriptReferenceChanger scripts, ScriptReferenceChange change, CancellationToken cancellationToken)
	{
		try
		{
			return await scripts.ChangeAsync(change, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
		{
			s_logger.Warn(exception, "The script {0} could not be changed.", change.File);

			return false;
		}
	}

	private ImageSlotState ReadState(ImageSlotFiles files)
	{
		ImageSlotState state = files.Slot.Locator switch
		{
			FixedFileLocator => ReadFixed(files),
			PakImageLocator => ReadPak(files),
			_ => ReadReferenced(files)
		};

		return state with { ScriptLocation = files.FindScriptLocation() };
	}

	private ImageSlotState ReadFixed(ImageSlotFiles files)
	{
		ImageSlot slot = files.Slot;

		if (files.PictureFile is not { } file)
			return slot.MayBeNotSet ? new ImageSlotState { Slot = slot, Status = ImageSlotStatus.NotSet } : Missing(files, Path.GetFileName(files.FixedFile ?? string.Empty));

		byte[] bytes = File.ReadAllBytes(file);
		DecodedImage? image = TryDecode(bytes);

		if (image is null)
			return new ImageSlotState { Slot = slot, Status = ImageSlotStatus.Unreadable, PicturePath = file, Problems = [new ImageProblem(ImageProblemKind.Unreadable, [ImageFixKind.ResetToDefault])] };

		ImageInfo info = ImageInspector.Inspect(image);
		ImageSlotStatus status = IsBlankPicture(slot, image) ? ImageSlotStatus.Blank : MatchesDefault(slot.Default, bytes) ? ImageSlotStatus.Default : ImageSlotStatus.Custom;

		return new ImageSlotState { Slot = slot, Status = status, PicturePath = file, Info = info, Problems = status == ImageSlotStatus.Blank ? [] : ImageChecker.CheckExisting(slot, info) };
	}

	private ImageSlotState ReadPak(ImageSlotFiles files)
	{
		ImageSlot slot = files.Slot;

		if (files.PictureFile is not { } file)
			return slot.MayBeNotSet ? new ImageSlotState { Slot = slot, Status = ImageSlotStatus.NotSet } : Missing(files, Path.GetFileName(files.FixedFile ?? string.Empty));

		byte[] bytes = File.ReadAllBytes(file);

		try
		{
			byte[] raw = UkLogoPak.Unpack(bytes);
			DecodedImage image = new(UkLogoPak.RawToPixels(raw), ImageFileFormat.Other, 24, FileHasAlpha: false);
			ImageSlotStatus status = UkLogoPak.IsBlank(raw) ? ImageSlotStatus.Blank : MatchesDefault(slot.Default, bytes) ? ImageSlotStatus.Default : ImageSlotStatus.Custom;

			return new ImageSlotState { Slot = slot, Status = status, PicturePath = file, Info = ImageInspector.Inspect(image) };
		}
		catch (InvalidDataException exception)
		{
			s_logger.Warn(exception, "The pak file {0} cannot be read.", file);

			return new ImageSlotState { Slot = slot, Status = ImageSlotStatus.Unreadable, PicturePath = file, Problems = [new ImageProblem(ImageProblemKind.Unreadable, [ImageFixKind.ResetToDefault])] };
		}
	}

	private ImageSlotState ReadReferenced(ImageSlotFiles files)
	{
		ImageSlot slot = files.Slot;

		if (!files.HasScript)
			return new ImageSlotState { Slot = slot, Status = ImageSlotStatus.ScriptMissing, CanChoose = false, Problems = [new ImageProblem(ImageProblemKind.ScriptMissing, [])] };

		if (files.Reference is not { } reference)
		{
			// The script names no picture: the slot may be left out, or the script has no place that the page can add a name to.
			bool canAdd = ScriptReferenceEditor.Compute(files.ScriptText ?? string.Empty, (ScriptReferenceLocator)slot.Locator, null, "x") is not null;

			return new ImageSlotState { Slot = slot, Status = ImageSlotStatus.NotSet, ScriptFile = files.ScriptFile, CanChoose = canAdd };
		}

		if (files.PictureFile is not { } file)
			return Missing(files, reference.Value);

		byte[] bytes = File.ReadAllBytes(file);
		DecodedImage? image = TryDecode(bytes);
		IReadOnlyList<ImageVersion> versions = files.FindVersions();

		if (image is null)
			return new ImageSlotState { Slot = slot, Status = ImageSlotStatus.Unreadable, PicturePath = file, ReferenceName = reference.Value, ScriptFile = files.ScriptFile, Versions = versions, Problems = [new ImageProblem(ImageProblemKind.Unreadable, [ImageFixKind.ResetToDefault])] };

		ImageInfo info = ImageInspector.Inspect(image);
		bool isDefault = slot.Default is ArchiveEntryDefault entry && string.Equals(reference.Value.Replace('/', '\\'), DefaultReference(slot, entry), StringComparison.OrdinalIgnoreCase) && MatchesDefault(slot.Default, bytes);

		return new ImageSlotState
		{
			Slot = slot,
			Status = isDefault ? ImageSlotStatus.Default : ImageSlotStatus.Custom,
			PicturePath = file,
			ReferenceName = reference.Value,
			ScriptFile = files.ScriptFile,
			Info = info,
			Versions = versions,
			Problems = [.. ImageChecker.CheckExisting(slot, info), .. VersionProblems(slot, versions)]
		};
	}

	// A version that is not near the shape of its folder is reported; the page does not change a file that the user put there, so the problem has no fix.
	private IEnumerable<ImageProblem> VersionProblems(ImageSlot slot, IReadOnlyList<ImageVersion> versions)
	{
		foreach (ImageVersion version in versions)
		{
			if (TryInspect(version.Path) is { } info && Math.Abs(info.Ratio / version.Shape.Ratio - 1d) > 0.03)
				yield return new ImageProblem(ImageProblemKind.VersionShape, []) { Shape = version.Shape, Actual = info.Size, FileName = Path.GetFileName(version.Path) };
		}
	}

	private static ImageSlotState Missing(ImageSlotFiles files, string name)
	{
		ImageSlot slot = files.Slot;

		return new ImageSlotState
		{
			Slot = slot,
			Status = ImageSlotStatus.Missing,
			ReferenceName = files.ReferenceName,
			ScriptFile = files.ScriptFile,
			Problems = [new ImageProblem(ImageProblemKind.Missing, slot.Default is not null ? [ImageFixKind.ResetToDefault] : []) { FileName = name }]
		};
	}

	private DecodedImage? LoadPicture(ImageSlotFiles files)
	{
		if (files.PictureFile is not { } file)
			return null;

		if (files.Slot.Locator is PakImageLocator)
		{
			try
			{
				return new DecodedImage(UkLogoPak.RawToPixels(UkLogoPak.Unpack(File.ReadAllBytes(file))), ImageFileFormat.Other, 24, FileHasAlpha: false);
			}
			catch (InvalidDataException)
			{
				return null;
			}
		}

		return TryDecode(file);
	}

	private DecodedImage? TryDecode(string file)
	{
		try
		{
			return TryDecode(File.ReadAllBytes(file));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	private DecodedImage? TryDecode(byte[] bytes)
	{
		try
		{
			return _decoder.Decode(bytes);
		}
		catch (InvalidDataException exception)
		{
			s_logger.Debug(exception, "A picture of a slot cannot be read.");

			return null;
		}
	}

	// The picture of a version is looked at once for as long as the file is as it is.
	private ImageInfo? TryInspect(string file)
	{
		try
		{
			var info = new FileInfo(file);

			// The key holds the length and the time of the file, so a picture that is saved again adds an entry; the cache is not allowed to grow for as long as the program runs.
			if (_infoCache.Count >= MaxCachedInfos)
				_infoCache.Clear();

			return _infoCache.GetOrAdd((file, info.Length, info.LastWriteTimeUtc.Ticks), _ => TryDecode(file) is { } image ? ImageInspector.Inspect(image) : null);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	private static bool IsBlankPicture(ImageSlot slot, DecodedImage image)
	{
		if (slot.Blank != BlankKind.BlackPixel || image.Width != 1 || image.Height != 1)
			return false;

		ReadOnlySpan<byte> pixel = image.Pixels.Pixels.Span;

		return pixel[0] == 0 && pixel[1] == 0 && pixel[2] == 0;
	}

	// The picture of the package is the picture of the slot when it is the same file, byte for byte.
	private bool MatchesDefault(ImageDefault? source, byte[] bytes)
	{
		if (source is null)
			return false;

		byte[]? defaultBytes = ReadDefault(source, bytes.Length);

		return defaultBytes is not null && defaultBytes.AsSpan().SequenceEqual(bytes);
	}

	// Reads the picture of the package; when a length is given, a picture of another length is not read at all (it cannot be the same).
	private byte[]? ReadDefault(ImageDefault source, long? length = null)
	{
		try
		{
			switch (source)
			{
				case TemplateFileDefault file:
					string path = ImageSlotFiles.Join(_resources.TemplatesDirectory, file.Path);

					return File.Exists(path) && (length is null || new FileInfo(path).Length == length) ? File.ReadAllBytes(path) : null;

				case ArchiveEntryDefault entry:
					string archivePath = ImageSlotFiles.Join(_resources.TemplatesDirectory, entry.Archive);

					if (!File.Exists(archivePath))
						return null;

					using (ZipArchive archive = ZipFile.OpenRead(archivePath))
					{
						ZipArchiveEntry? zipEntry = archive.GetEntry(entry.Entry);

						if (zipEntry is null || (length is not null && zipEntry.Length != length))
							return null;

						using Stream stream = zipEntry.Open();
						using var memory = new MemoryStream();

						stream.CopyTo(memory);

						return memory.ToArray();
					}

				default:
					return null;
			}
		}
		catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The picture of the package of a slot cannot be read.");

			return null;
		}
	}

	private static byte[] BlankBytes(ImageSlot slot)
	{
		if (slot.Locator is PakImageLocator)
			return UkLogoPak.Pack(UkLogoPak.Blank());

		return ImageEncoder.EncodeBitmap24(new RasterImage(1, 1, new byte[] { 0, 0, 0, 255 }));
	}

	// What the script has to name for the picture of the package: the file name for a game flow (the game looks in its folders), and the path from the engine folder for a Lua script.
	private static string DefaultReference(ImageSlot slot, ArchiveEntryDefault entry)
	{
		if (slot.Locator is GameflowJsonPathLocator)
			return entry.FileName;

		const string enginePrefix = "Engine/";

		string path = entry.Entry.StartsWith(enginePrefix, StringComparison.Ordinal) ? entry.Entry[enginePrefix.Length..] : entry.Entry;

		return path.Replace('/', '\\');
	}

	private PendingChange PrepareUse(Project project, ImageSlotFiles files, ImageCandidate candidate, ImageSlotUndo undo)
	{
		ImageSlot slot = files.Slot;

		switch (slot.Locator)
		{
			case PakImageLocator:
				string pakFile = files.FixedFile ?? throw new ImageSlotException(ImageSlotProblem.NotAvailable, "The slot has no file.");

				Write(project, pakFile, UkLogoPak.Pack(candidate.RenderRaw()), undo);

				return new PendingChange(ImageChangeKind.PictureUsed, pakFile, null, null);

			case FixedFileLocator fixedFile:
				string target = files.FixedFile ?? throw new ImageSlotException(ImageSlotProblem.NotAvailable, "The slot has no file.");
				ImageOutput output = candidate.Render(Path.GetExtension(fixedFile.Path));

				Write(project, target, output.Bytes, undo);

				return new PendingChange(ImageChangeKind.PictureUsed, target, null, null);

			default:
				return PrepareReferencedUse(project, files, candidate, undo);
		}
	}

	// A picture that a script names is written where the game finds it. A picture of another type than the name says is written under the same name with its own extension, and the script
	// is changed to name it; the versions for other shapes follow it under the new name. The file that the script named before stays where it is.
	private PendingChange PrepareReferencedUse(Project project, ImageSlotFiles files, ImageCandidate candidate, ImageSlotUndo undo)
	{
		ImageSlot slot = files.Slot;

		if (!files.HasScript || files.ScriptFile is not { } scriptFile)
			throw new ImageSlotException(ImageSlotProblem.ScriptNotFound, "The script that names the picture was not found.");

		ImageOutput output = candidate.Render();
		string? oldName = files.ReferenceName;
		string newName = oldName is null ? NewReference(slot, output.Extension) : WithExtension(oldName, output.Extension);

		string target = TargetFile(files, newName);

		Write(project, target, output.Bytes, undo);

		// The versions have the file name of the picture; those of another type are made again in the type of the picture (a PNG or a bitmap).
		foreach (ImageVersion version in files.FindVersions())
		{
			if (string.Equals(Path.GetExtension(version.Path), output.Extension, StringComparison.OrdinalIgnoreCase))
				continue;

			string versionFile = Path.Combine(Path.GetDirectoryName(version.Path) ?? string.Empty, Path.GetFileName(target));

			Write(project, versionFile, ConvertFile(version.Path, output.Extension), undo);
		}

		ScriptReferenceChange? change = oldName is not null && string.Equals(oldName, newName, StringComparison.Ordinal)
			? null
			: new ScriptReferenceChange(scriptFile, (ScriptReferenceLocator)slot.Locator, oldName, newName);

		return new PendingChange(ImageChangeKind.PictureUsed, target, newName, change);
	}

	private PendingChange PrepareReset(Project project, ImageSlotFiles files, ImageSlotUndo undo)
	{
		ImageSlot slot = files.Slot;
		ImageDefault source = slot.Default ?? throw new ImageSlotException(ImageSlotProblem.NotAvailable, "The slot has no picture in the package.");
		byte[] bytes = ReadDefault(source) ?? throw new ImageSlotException(ImageSlotProblem.DefaultMissing, "The picture of the package is not in the templates of the IDE.");

		if (slot.Locator is FixedFileLocator or PakImageLocator)
		{
			string target = files.FixedFile ?? throw new ImageSlotException(ImageSlotProblem.NotAvailable, "The slot has no file.");

			Write(project, target, bytes, undo);

			return new PendingChange(ImageChangeKind.DefaultRestored, target, null, null);
		}

		if (source is not ArchiveEntryDefault entry || files.ScriptFile is not { } scriptFile)
			throw new ImageSlotException(ImageSlotProblem.ScriptNotFound, "The script that names the picture was not found.");

		// The package's picture goes back under its own name, where the game looks for it: next to the picture that is there when it has that name, otherwise in the folder that the
		// project's pictures are written to. The script is changed back to name it.
		string defaultName = DefaultReference(slot, entry);
		string? oldName = files.ReferenceName;
		string targetFile = oldName is not null && string.Equals(oldName.Replace('/', '\\'), defaultName, StringComparison.OrdinalIgnoreCase) && files.PictureFile is not null
			? files.PictureFile
			: TargetFile(files, defaultName);

		Write(project, targetFile, bytes, undo);

		ScriptReferenceChange? change = oldName is not null && string.Equals(oldName, defaultName, StringComparison.Ordinal)
			? null
			: new ScriptReferenceChange(scriptFile, (ScriptReferenceLocator)slot.Locator, oldName, defaultName);

		return new PendingChange(ImageChangeKind.DefaultRestored, targetFile, defaultName, change);
	}

	private PendingChange PrepareVersion(Project project, ImageSlotFiles files, ScreenShape shape, ImageCandidate candidate, ImageSlotUndo undo)
	{
		ImageSlot slot = files.Slot;

		if (slot.ShapeVersions is null || files.PictureFile is not { } main || files.ScriptFile is not { } scriptFile || files.ReferenceName is not { } oldName)
			throw new ImageSlotException(ImageSlotProblem.NotAvailable, "The slot has no picture to make a version of.");

		string newName = oldName;
		ScriptReferenceChange? change = null;

		// A version has the file name of the picture, so a picture that is saved as a PNG takes its versions along: all of them are made again as PNG files under the new name.
		if (candidate.SavesBothAsPng && !string.Equals(Path.GetExtension(main), ".png", StringComparison.OrdinalIgnoreCase))
		{
			newName = WithExtension(oldName, ".png");

			string newMain = Path.Combine(Path.GetDirectoryName(main) ?? files.EngineRoot, Path.GetFileName(newName));

			Write(project, newMain, ConvertFile(main, ".png"), undo);

			foreach (ImageVersion existing in files.FindVersions())
			{
				string versionFile = Path.Combine(Path.GetDirectoryName(existing.Path) ?? files.EngineRoot, Path.GetFileName(newMain));

				if (!string.Equals(Path.GetExtension(existing.Path), ".png", StringComparison.OrdinalIgnoreCase))
					Write(project, versionFile, ConvertFile(existing.Path, ".png"), undo);
			}

			main = newMain;
			change = new ScriptReferenceChange(scriptFile, (ScriptReferenceLocator)slot.Locator, oldName, newName);
		}

		string folder = files.VersionFolder(shape) ?? throw new ImageSlotException(ImageSlotProblem.NotAvailable, "The slot has no folder for versions.");
		string target = Path.Combine(folder, Path.GetFileName(main));
		ImageOutput output = candidate.Render(Path.GetExtension(main));

		Write(project, target, output.Bytes, undo);

		return new PendingChange(ImageChangeKind.VersionAdded, target, newName, change);
	}

	// Where a picture that has a name is written: where the game flow finds it (next to the picture that is there, or in the folder that the pictures of the project are written to), or the
	// path from the engine folder that a Lua script gives.
	private static string TargetFile(ImageSlotFiles files, string name)
	{
		if (files.Slot.Locator is GameflowJsonPathLocator)
			return Path.Combine(files.PictureFolder ?? files.WriteFolder(), Path.GetFileName(name));

		return ImageSlotFiles.JoinInside(files.EngineRoot, name) ?? throw new ImageSlotException(ImageSlotProblem.WriteFailed, "The name " + name + " leads out of the engine folder.") { Detail = Path.GetFileName(name) };
	}

	private static string NewReference(ImageSlot slot, string extension)
	{
		string stem = slot.NewReferenceStem
			?? (slot.Default is ArchiveEntryDefault entry ? Path.ChangeExtension(DefaultReference(slot, entry), null) : throw new ImageSlotException(ImageSlotProblem.NotAvailable, "The slot has no name for a new picture."));

		return stem + extension;
	}

	private static string WithExtension(string name, string extension)
		=> string.Equals(Path.GetExtension(name), extension, StringComparison.OrdinalIgnoreCase) ? name : Path.ChangeExtension(name, extension);

	// A picture of another type than the one that the picture itself has is written again as that type (a PNG or a bitmap).
	private byte[] ConvertFile(string file, string extension)
	{
		DecodedImage image = TryDecode(file) ?? throw new ImageSlotException(ImageSlotProblem.WriteFailed, "The picture " + Path.GetFileName(file) + " cannot be read.") { Detail = Path.GetFileName(file) };

		return extension switch
		{
			".png" => ImageEncoder.EncodePng(image.Pixels),
			".bmp" => ImageEncoder.EncodeBitmap24(image.Pixels),
			_ => throw new ImageSlotException(ImageSlotProblem.WriteFailed, "A picture is never written as " + extension + ".")
		};
	}

	// Writes a file atomically, and remembers what it was for the undo. A file is written inside the engine folder and never through a link that leads out of it.
	private static void Write(Project project, string path, byte[] bytes, ImageSlotUndo undo)
	{
		if (!ImageSlotFiles.IsInsideWithoutLinks(project.EngineRoot, path))
			throw new ImageSlotException(ImageSlotProblem.WriteFailed, "The file " + path + " is not inside the engine folder, or a link leads out of it on the way.") { Detail = Path.GetFileName(path) };

		try
		{
			byte[]? previous = File.Exists(path) ? File.ReadAllBytes(path) : null;

			undo.RecordFile(project, path, previous);

			_ = Directory.CreateDirectory(Path.GetDirectoryName(path) ?? project.EngineRoot);

			s_writer.WriteAsync(path, bytes, AtomicWriteOptions.Default, CancellationToken.None).GetAwaiter().GetResult().ThrowIfNotWritten(path);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new ImageSlotException(ImageSlotProblem.WriteFailed, "The file " + path + " could not be written.", exception) { Detail = Path.GetFileName(path) };
		}
	}

	// Removes a file into the recycle bin, and remembers what it held for the undo.
	private void Remove(Project project, string path, ImageSlotUndo undo)
	{
		if (!ImageSlotFiles.IsInsideWithoutLinks(project.EngineRoot, path))
			throw new ImageSlotException(ImageSlotProblem.WriteFailed, "The file " + path + " is not inside the engine folder, or a link leads out of it on the way.") { Detail = Path.GetFileName(path) };

		try
		{
			byte[] previous = File.ReadAllBytes(path);

			_recycler.RecycleFile(path);
			undo.RecordFile(project, path, previous);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new ImageSlotException(ImageSlotProblem.WriteFailed, "The file " + path + " could not be removed.", exception) { Detail = Path.GetFileName(path) };
		}
	}

	private static string RelativeToEngine(Project project, string file)
		=> Path.GetRelativePath(project.EngineRoot, file).Replace('\\', '/');

	private sealed class NoReferenceChanges : IScriptReferenceChanger
	{
		public static readonly NoReferenceChanges Instance = new();

		public Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default)
			=> Task.FromResult(true);
	}

	private sealed record PendingChange(ImageChangeKind Kind, string File, string? ReferenceName, ScriptReferenceChange? Script);
}
