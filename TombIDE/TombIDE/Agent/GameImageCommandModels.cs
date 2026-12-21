using System.Collections.Generic;
using System.ComponentModel;

namespace TombIDE.Agent;

/// <summary>The arguments of <c>game.listImages</c>.</summary>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record ListGameImagesArguments(
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The arguments of <c>game.setImage</c>.</summary>
/// <param name="Slot">The id of the slot.</param>
/// <param name="File">The picture.</param>
/// <param name="Fixes">The fixes for a picture that the slot does not take as it is.</param>
/// <param name="Blank">Whether the blank of the slot is written.</param>
/// <param name="Reset">Whether the picture of the engine is brought back.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record SetGameImageArguments(
	[property: Description("The id of the slot, as game.listImages lists it, such as loading-screen or title-logo.")] string Slot,
	[property: Description("The full path of the picture to use for the slot, of a type that the slot accepts (game.listImages lists them). A picture that the game reads as it is is copied; another is converted, and a picture that the script names under another type changes that name in the script. Give file, blank or reset.")] string? File = null,
	[property: Description("For a picture that the slot does not take as it is: resize scales a picture of the right shape down, fit scales it down inside the size with bars, fill crops its middle to the shape and scales it down, roundAlpha makes every pixel transparent or opaque for a game that does not blend, saveBothAsPng saves the picture and the name in the script as PNG. Each fix must be offered for a problem of the picture; without the fixes it needs the picture is refused, and the refusal names the problems and their fixes. Empty by default.")] IReadOnlyList<PictureFix>? Fixes = null,
	[property: Description("True to write what Use Blank writes, instead of a picture: a black screen for a full-screen picture, or no logo. Only a slot that game.listImages says canUseBlank has one. False by default.")] bool Blank = false,
	[property: Description("True to bring back the picture of the engine, as Reset to default does, and the name that the script gives it. Only a slot that game.listImages says canReset has one. False by default.")] bool Reset = false,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>A slot of the in-game pictures of a project, as an agent reads it.</summary>
/// <param name="Id">The id of the slot.</param>
/// <param name="Status">What the slot holds.</param>
/// <param name="PictureFile">The picture.</param>
/// <param name="ScriptName">The name that the script gives the picture.</param>
/// <param name="ScriptFile">The script that names the picture.</param>
/// <param name="Width">The width of the picture.</param>
/// <param name="Height">The height of the picture.</param>
/// <param name="AllowedSizes">The sizes that the game takes.</param>
/// <param name="AcceptedExtensions">The types of files that the slot takes.</param>
/// <param name="CanChoose">Whether a picture can be chosen.</param>
/// <param name="CanUseBlank">Whether the slot offers its blank.</param>
/// <param name="CanReset">Whether the slot offers the picture of the engine.</param>
/// <param name="Versions">The versions of the picture for shapes of screen.</param>
/// <param name="Problems">What is wrong with the picture.</param>
internal sealed record GameImageEntry(
	[property: Description("The id of the slot, which game.setImage takes.")] string Id,
	[property: Description("What the slot holds: Default (the picture of the engine), Custom, Blank, NotSet (the script names none), Missing, Unreadable or ScriptMissing.")] string Status,
	[property: Description("The full path of the picture, or nothing when the slot has no file.")] string? PictureFile,
	[property: Description("The name that the script gives the picture, or nothing for a slot that no script names.")] string? ScriptName,
	[property: Description("The full path of the script that names the picture, or nothing.")] string? ScriptFile,
	[property: Description("The width of the picture in pixels, or nothing.")] int? Width,
	[property: Description("The height of the picture in pixels, or nothing.")] int? Height,
	[property: Description("The sizes that the game takes, as width x height; empty when it takes any size.")] IReadOnlyList<string> AllowedSizes,
	[property: Description("The extensions of the files that the slot takes.")] IReadOnlyList<string> AcceptedExtensions,
	[property: Description("Whether a picture can be set; false when the script has no place for its name.")] bool CanChoose,
	[property: Description("Whether blank true is offered: the slot has a blank and does not hold it.")] bool CanUseBlank,
	[property: Description("Whether reset true is offered: the engine has a picture for the slot that it does not hold.")] bool CanReset,
	[property: Description("The shapes of screen (such as 16:9) that the picture has versions for, which the game picks among; they are changed on the Game page.")] IReadOnlyList<string> Versions,
	[property: Description("What is wrong with the picture, each with the fixes that game.setImage takes for it; empty when nothing is.")] IReadOnlyList<string> Problems);

/// <summary>The answer of <c>game.listImages</c>.</summary>
/// <param name="Project">The name of the project.</param>
/// <param name="Slots">The slots.</param>
internal sealed record GameImageListAnswer(
	[property: Description("The name of the project.")] string Project,
	[property: Description("The in-game pictures that the engine of the project lets the Game page change; empty for an engine that has none.")] IReadOnlyList<GameImageEntry> Slots);

/// <summary>The answer of <c>game.setImage</c>.</summary>
/// <param name="Changed">Whether a file was written.</param>
/// <param name="Slot">The slot after the command.</param>
internal sealed record GameImageAnswer(
	[property: Description("Whether a file was written; false when the slot held what was asked already.")] bool Changed,
	[property: Description("The slot as it is after the command.")] GameImageEntry Slot);
