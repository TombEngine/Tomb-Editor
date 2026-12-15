using System;
using System.Collections.Generic;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Game;

/// <summary>
/// What a slot holds in a project (plan step 8.2b, the states of the slots in U09).
/// </summary>
public enum ImageSlotStatus
{
	/// <summary>The picture is the one of the engine's package.</summary>
	Default,

	/// <summary>The picture is another one: a picture of the user.</summary>
	Custom,

	/// <summary>The slot holds what Use Blank writes: the game shows a black screen or no logo.</summary>
	Blank,

	/// <summary>The script names no picture (a slot that it may leave out): the game shows something else.</summary>
	NotSet,

	/// <summary>The picture is not there: the script names a file that the project lacks, or the file of the slot is gone.</summary>
	Missing,

	/// <summary>The picture is there but cannot be read.</summary>
	Unreadable,

	/// <summary>The script that names the picture is not there, so the slot cannot say which picture it is.</summary>
	ScriptMissing
}

/// <summary>
/// A version of a picture for a shape of screen: the same file name in a folder that is named after the shape.
/// </summary>
/// <param name="Shape">The shape of the folder.</param>
/// <param name="Path">The full path of the file.</param>
/// <param name="IsOffered">Whether the page offers the shape (<see cref="ShapeVersionRules.Offered"/>); another folder that is named after a shape is listed because the game uses it too.</param>
public sealed record ImageVersion(ScreenShape Shape, string Path, bool IsOffered);

/// <summary>
/// What a slot holds in a project, as the page shows it.
/// </summary>
public sealed record ImageSlotState
{
	/// <summary>The slot.</summary>
	public required ImageSlot Slot { get; init; }

	/// <summary>What the slot holds.</summary>
	public required ImageSlotStatus Status { get; init; }

	/// <summary>The full path of the file of the picture; <see langword="null"/> when the slot has no file.</summary>
	public string? PicturePath { get; init; }

	/// <summary>The name that the script gives the picture, as it is written; <see langword="null"/> for a slot that no script names or that names none.</summary>
	public string? ReferenceName { get; init; }

	/// <summary>The full path of the script that names the picture; <see langword="null"/> for a slot that no script names, or when the script is not there.</summary>
	public string? ScriptFile { get; init; }

	/// <summary>Where the link of the slot to its script goes (<see cref="ImageSlot.ScriptLinkFile"/>): at the name of the picture, or where the name would be added; <see langword="null"/> for a slot without a link, or when the script is not there.</summary>
	public ScriptLocation? ScriptLocation { get; init; }

	/// <summary>What the inspector found out about the picture, or <see langword="null"/> when there is none to look at.</summary>
	public ImageInfo? Info { get; init; }

	/// <summary>The versions of the picture for other shapes of screen, the narrowest shape first.</summary>
	public IReadOnlyList<ImageVersion> Versions { get; init; } = [];

	/// <summary>What is wrong with the files of the slot as they are.</summary>
	public IReadOnlyList<ImageProblem> Problems { get; init; } = [];

	/// <summary>Whether a picture can be chosen for the slot (a slot whose script has no place for a name cannot).</summary>
	public bool CanChoose { get; init; } = true;

	/// <summary>Whether the slot has a blank that it does not hold already.</summary>
	public bool CanUseBlank => Slot.Blank != BlankKind.None && Status != ImageSlotStatus.Blank;

	/// <summary>Whether the engine's package has a picture for the slot that the slot does not hold already.</summary>
	public bool CanReset => Slot.Default is not null && Status != ImageSlotStatus.Default && Status != ImageSlotStatus.ScriptMissing;

	/// <summary>
	/// Whether the picture is missing and the slot says that this is fine, an information and not a problem (the intro image of the Tomb Engine, which the template names and no
	/// package ships).
	/// </summary>
	public bool IsInformation => Status == ImageSlotStatus.Missing && Slot.MissingFileIsInformation;

	/// <summary>The problems that count in the problem counts of the page: an information is not one.</summary>
	public IReadOnlyList<ImageProblem> CountedProblems => IsInformation ? [] : Problems;
}

/// <summary>
/// What a change of a slot did.
/// </summary>
public enum ImageChangeKind
{
	/// <summary>A picture was written.</summary>
	PictureUsed,

	/// <summary>The blank was written.</summary>
	BlankUsed,

	/// <summary>The picture of the package was brought back.</summary>
	DefaultRestored,

	/// <summary>A version for a shape of screen was written.</summary>
	VersionAdded,

	/// <summary>A version for a shape of screen was removed.</summary>
	VersionRemoved,

	/// <summary>A picture was removed (the splash screen).</summary>
	PictureRemoved
}

/// <summary>
/// A change that was made to a slot, with what takes it back.
/// </summary>
/// <param name="Kind">What was done.</param>
/// <param name="File">The file that was written or removed, relative to the engine folder with forward slashes.</param>
/// <param name="ReferenceName">The name that the script gives the picture now, or <see langword="null"/> for a slot that no script names.</param>
/// <param name="Undo">Takes the change back.</param>
public sealed record ImageChange(ImageChangeKind Kind, string File, string? ReferenceName, ImageSlotUndo Undo);

/// <summary>
/// Why a change of a slot was not made.
/// </summary>
public enum ImageSlotProblem
{
	/// <summary>The picture has problems that were not fixed.</summary>
	PictureHasProblems,

	/// <summary>The slot has no blank, or no picture in the package.</summary>
	NotAvailable,

	/// <summary>The script that names the picture is not there or does not name it where the page can change it.</summary>
	ScriptNotFound,

	/// <summary>The script was not changed: it names another picture than the page expected, or has no place for the name.</summary>
	ScriptNotChanged,

	/// <summary>The picture of the package is not in the templates of the IDE.</summary>
	DefaultMissing,

	/// <summary>The file or folder cannot be written, or it is a link that leads out of the engine folder.</summary>
	WriteFailed,

	/// <summary>The script that names the picture is open in the Scripting Studio with changes that are not saved: the change of its name would stay in the editor, so nothing is changed until the script is saved or closed.</summary>
	ScriptUnsaved,

	/// <summary>The script that names the picture is not a UTF-8 text file: writing it back as UTF-8 would change its characters, so the file is not changed.</summary>
	ScriptEncoding
}

/// <summary>
/// A change of a slot that cannot be made. The files of the slot are as they were.
/// </summary>
public sealed class ImageSlotException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="problem">Why the change was not made.</param>
	/// <param name="message">The message.</param>
	/// <param name="innerException">The error that ended the change, if there was one.</param>
	public ImageSlotException(ImageSlotProblem problem, string message, Exception? innerException = null)
		: base(message, innerException)
		=> Problem = problem;

	/// <summary>Why the change was not made.</summary>
	public ImageSlotProblem Problem { get; }

	/// <summary>The name of the file that the problem is about (the file that could not be written, the script that has unsaved changes), for the text that tells the user; <see langword="null"/> when no file is meant. The message is for the log.</summary>
	public string? Detail { get; init; }
}
