using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// How a game draws a full-screen picture on a screen of another shape than the picture (plan step 8.2a). The Game page draws the preview by this rule, so a change of an engine's
/// behavior is a change of its data.
/// </summary>
public enum ScreenFit
{
	/// <summary>The picture is not a full-screen picture (a logo): it keeps its shape and has no screen shape preview.</summary>
	None,

	/// <summary>The picture is stretched to the screen, whatever its shape (the classic engines; the rule of the old IDE, to be confirmed in the game).</summary>
	Stretch,

	/// <summary>
	/// The picture keeps its shape: stretched to fill when the shapes differ by at most one tenth, otherwise centered with bars at the sides when it is narrower than the screen, and
	/// centered and cropped at the sides when it is wider (TRX).
	/// </summary>
	Smart,

	/// <summary>The picture fills the screen and is cropped to fit: at the top and bottom on a screen that is wider than the picture, at the sides on a narrower one (Tomb Engine).</summary>
	Cover
}

/// <summary>
/// What "Use Blank" writes for a slot.
/// </summary>
public enum BlankKind
{
	/// <summary>The game has no blank for this picture; the slot offers none.</summary>
	None,

	/// <summary>A picture of one black pixel (the game shows a black screen).</summary>
	BlackPixel,

	/// <summary>A picture of the size of the slot that is black everywhere (the game draws no logo).</summary>
	BlackImage
}

/// <summary>
/// The pictures of a slot that are made for other screen shapes: a game that has them looks for the same file name in a folder that is named after a shape, next to the picture.
/// </summary>
/// <param name="PictureShape">The shape that the game ranks the picture itself as when it picks among the versions.</param>
/// <param name="Offered">The shapes that the Game page offers to add a version for; every other folder that is named after a shape is listed too.</param>
public sealed record ShapeVersionRules(ScreenShape PictureShape, IReadOnlyList<ScreenShape> Offered);

/// <summary>
/// One picture of the game that the Game page lets the user change: where the file is, what the game accepts, what blank and default mean, and how the game draws it. The slots of an
/// engine are data of its <see cref="EngineDefinition"/> (<see cref="EngineDefinition.Images"/>); the page and the services work through the slots and have no branch on the engine.
/// </summary>
public sealed record ImageSlot
{
	/// <summary>The id of the slot, which is stable (a Command Center entry and the remembered state use it).</summary>
	public required string Id { get; init; }

	/// <summary>The key of the label of the slot in the localization files (<c>Game.Slot.LegalScreen</c>).</summary>
	public required string LabelKey { get; init; }

	/// <summary>How the file of the picture is found.</summary>
	public required ImageLocator Locator { get; init; }

	/// <summary>What the game accepts for the picture.</summary>
	public required ImageRules Rules { get; init; }

	/// <summary>What Use Blank writes; <see cref="BlankKind.None"/> when the slot has no blank.</summary>
	public BlankKind Blank { get; init; } = BlankKind.None;

	/// <summary>Where the picture of the engine's package is, for Reset to Default; <see langword="null"/> when no package ships a picture for the slot.</summary>
	public ImageDefault? Default { get; init; }

	/// <summary>How the game draws the picture on another shape of screen; <see cref="ScreenFit.None"/> for a logo.</summary>
	public ScreenFit Fit { get; init; } = ScreenFit.None;

	/// <summary>The versions for other screen shapes that the game picks among, or <see langword="null"/> when the game has none for this picture.</summary>
	public ShapeVersionRules? ShapeVersions { get; init; }

	/// <summary>
	/// Whether the script may leave the picture out (the menu image of TRX): a script that does not name one is not a problem, and the game then shows something else.
	/// </summary>
	public bool MayBeNotSet { get; init; }

	/// <summary>
	/// Whether a file that the script names and the project lacks is an information, not a problem (the intro image of the Tomb Engine, whose template names a file that no package
	/// ships; the game skips the picture).
	/// </summary>
	public bool MissingFileIsInformation { get; init; }

	/// <summary>
	/// The name, without its extension, that a picture is given when the script names none and the package of the engine has no picture to take the name from (the intro image of the
	/// Tomb Engine); <see langword="null"/> when the name follows the picture of the package. It is written the way the script writes names (<c>Screens\intro</c>).
	/// </summary>
	public string? NewReferenceStem { get; init; }

	/// <summary>The name of the script file that the slot offers to open (<c>Gameflow.lua</c> and <c>Settings.lua</c> in the script folder; <c>gameflow.json5</c> of a TRX game, which is where the layout of the project puts it); <see langword="null"/> for none.</summary>
	public string? ScriptLinkFile { get; init; }

	/// <summary>Whether the picture fills the screen (it has a screen shape preview).</summary>
	public bool IsFullScreen => Fit != ScreenFit.None;

	/// <summary>Whether the picture is a file that a script names (so a picture of another type changes a name in the script).</summary>
	public bool IsScriptReferenced => Locator is ScriptReferenceLocator;
}
