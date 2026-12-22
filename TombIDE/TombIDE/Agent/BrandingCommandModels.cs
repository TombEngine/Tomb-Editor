using System.Collections.Generic;
using System.ComponentModel;
using TombIDE.Core.Game;

namespace TombIDE.Agent;

/// <summary>The arguments of <c>game.renameLauncher</c>.</summary>
/// <param name="Name">The new name of the launcher.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record RenameLauncherArguments(
	[property: Description("The new name of the launcher, without .exe (an .exe at its end is dropped). The characters that a file name cannot have are left out. It cannot be the name of another file or folder of the project folder, or the name of the program of the engine that the launcher starts.")] string Name,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The answer of <c>game.renameLauncher</c>.</summary>
/// <param name="Renamed">Whether the launcher was renamed.</param>
/// <param name="OldFile">The launcher before.</param>
/// <param name="NewFile">The launcher now.</param>
internal sealed record LauncherRenameAnswer(
	[property: Description("Whether the launcher was renamed; false when it had the name already, and nothing was changed.")] bool Renamed,
	[property: Description("The full path of the launcher before the command.")] string OldFile,
	[property: Description("The full path of the launcher after the command. Launch Game, the splash preview and Publish find it under any name.")] string NewFile);

/// <summary>The arguments of <c>game.changeIcon</c>.</summary>
/// <param name="File">The icon file.</param>
/// <param name="Reset">Whether the default icon of the engine is written.</param>
/// <param name="AddMissingSizes">Whether the sizes that the icon lacks are made from its largest image.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record ChangeIconArguments(
	[property: Description("The full path of the icon file (.ico) to write into the launcher. It needs images of 256, 48, 32 and 16 pixels. Give file, reset, or addMissingSizes alone.")] string? File = null,
	[property: Description("True to write the default icon of the engine into the launcher, as Reset to Default does, instead of a file. False by default.")] bool Reset = false,
	[property: Description("True to make the sizes that the icon lacks from a larger image of it, as Add missing sizes on the Game page does. With file it fixes that icon; without file and reset it fixes the icon that the launcher has now, and is refused when that icon lacks nothing that can be made. Without it an icon file that lacks a size is refused, and the refusal names the sizes. The 256 pixel image cannot be made from a smaller one. False by default.")] bool AddMissingSizes = false,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The answer of <c>game.changeIcon</c>.</summary>
/// <param name="Changed">Whether the launcher was written.</param>
/// <param name="LauncherFile">The launcher.</param>
/// <param name="Status">What can be told of the icon.</param>
/// <param name="Sizes">The sizes of the images of the icon.</param>
/// <param name="MissingSizes">The sizes that the icon needs and lacks.</param>
/// <param name="IsDefault">Whether the icon is the default of the engine.</param>
internal sealed record LauncherIconAnswer(
	[property: Description("Whether the icon of the launcher was written; false for a reset when the icon was the default already.")] bool Changed,
	[property: Description("The full path of the launcher.")] string LauncherFile,
	[property: Description("What can be told of the icon of the launcher after the command: Ready (it has an icon), NoIcon or Unreadable.")] string Status,
	[property: Description("The edges, in pixels, of the square images of the icon of the launcher after the command, the largest first.")] IReadOnlyList<int> Sizes,
	[property: Description("The edges, in pixels, of the images that Windows needs (256, 48, 32 and 16) and that the icon lacks; empty when it has them all.")] IReadOnlyList<int> MissingSizes,
	[property: Description("Whether the icon is the default icon of the engine.")] bool IsDefault);

/// <summary>A fix of the Game page that makes a picture fit a slot, as an agent names it.</summary>
internal enum PictureFix
{
	/// <summary>Scale a picture of the right shape down to the largest size it holds.</summary>
	Resize,

	/// <summary>Scale the picture down to fit inside the size, with transparent (a logo) or black bars.</summary>
	Fit,

	/// <summary>Crop the middle of the picture to the shape of the size and scale it down.</summary>
	Fill,

	/// <summary>Make every pixel transparent or opaque, for a game that does not blend.</summary>
	RoundAlpha,

	/// <summary>Crop the middle of a version of a picture to the shape of its screen.</summary>
	CropToShape,

	/// <summary>Save the picture, its versions and the name in the script as PNG files.</summary>
	SaveBothAsPng
}

/// <summary>The arguments of <c>game.changeSplash</c>.</summary>
/// <param name="File">The picture.</param>
/// <param name="Remove">Whether the picture is removed.</param>
/// <param name="Fix">The fix for a picture of the wrong size.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record ChangeSplashArguments(
	[property: Description("The full path of the picture (.bmp, .png, .jpg or .tga) to show on the splash screen of the launcher. A 24-bit bitmap of 512 x 256, 768 x 384 or 1024 x 512 pixels is copied as it is; another type is converted to a bitmap. Give either file or remove.")] string? File = null,
	[property: Description("True to remove the picture of the splash screen (the file goes to the recycle bin), so the launcher shows no splash screen, instead of a file. False by default.")] bool Remove = false,
	[property: Description("For a picture whose size the launcher does not take: resize scales a 2 to 1 picture down, fit scales it down inside the size with black bars, fill crops its middle to 2 to 1 and scales it down; the other fixes are not offered for the splash screen. Without it such a picture is refused, and the refusal names the fixes that it can take. Empty by default.")] PictureFix? Fix = null,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The answer of <c>game.changeSplash</c>.</summary>
/// <param name="Changed">Whether the picture was written or removed.</param>
/// <param name="Status">What the splash screen holds.</param>
/// <param name="PictureFile">The picture.</param>
/// <param name="Width">The width of the picture.</param>
/// <param name="Height">The height of the picture.</param>
/// <param name="Problems">What is wrong with the picture.</param>
internal sealed record SplashAnswer(
	[property: Description("Whether the picture was written or removed; false for a remove when the project had no picture.")] bool Changed,
	[property: Description("What the splash screen holds after the command: Custom (a picture), NotSet (no picture, so no splash screen), or Unreadable.")] string Status,
	[property: Description("The full path of the picture (splash.bmp in the engine folder), or nothing when there is none.")] string? PictureFile,
	[property: Description("The width of the picture in pixels, or nothing.")] int? Width,
	[property: Description("The height of the picture in pixels, or nothing.")] int? Height,
	[property: Description("What is wrong with the picture that the project has, such as a size that the launcher does not take; empty when nothing is.")] IReadOnlyList<string> Problems);

/// <summary>A bar of the splash screen as an agent gives or reads it.</summary>
/// <param name="Flow">The direction of the gradient.</param>
/// <param name="StartColor">The color at the start.</param>
/// <param name="StartOpacity">The opacity of the start color.</param>
/// <param name="EndColor">The color at the end.</param>
/// <param name="EndOpacity">The opacity of the end color.</param>
internal sealed record SplashBarSettings(
	[property: Description("The direction in which the color changes. Leave it out to keep it.")] SplashGradientFlow? Flow = null,
	[property: Description("The color at the start, as #RRGGBB, #RGB or an HTML color name such as Black. Leave it out to keep it.")] string? StartColor = null,
	[property: Description("The opacity of the start color, from 0 (transparent) to 255 (opaque). Leave it out to keep it.")] int? StartOpacity = null,
	[property: Description("The color at the end, as #RRGGBB, #RGB or an HTML color name. Leave it out to keep it.")] string? EndColor = null,
	[property: Description("The opacity of the end color, from 0 to 255. Leave it out to keep it.")] int? EndOpacity = null);

/// <summary>The arguments of <c>game.getSplash</c>.</summary>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record GetSplashArguments(
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The arguments of <c>game.setSplashSettings</c>.</summary>
/// <param name="TopBar">The change of the bar at the top.</param>
/// <param name="BottomBar">The change of the bar at the bottom.</param>
/// <param name="TextColor">The color of the text.</param>
/// <param name="Accent">The accent of the window.</param>
/// <param name="DisplaySeconds">How long the splash screen is shown.</param>
/// <param name="RestoreDefaults">Whether the settings of a new project are written first.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record SetSplashSettingsArguments(
	[property: Description("The bar at the top: the values to change; the others are kept. The bars are drawn only around a picture, so they can be changed only while the splash screen has one (game.changeSplash).")] SplashBarSettings? TopBar = null,
	[property: Description("The bar at the bottom: the values to change; the others are kept. Like the top bar, it needs a picture.")] SplashBarSettings? BottomBar = null,
	[property: Description("The color of the text, as #RRGGBB, #RGB or an HTML color name. Leave it out to keep it.")] string? TextColor = null,
	[property: Description("The accent of the window: none (the bars over black) or acrylicBlur (the desktop blurred behind them), or the accent that the file has already (allowedAccents of game.getSplash). Leave it out to keep it.")] SplashAccent? Accent = null,
	[property: Description("How long the splash screen is shown, in seconds from 1.0 to 5.0; the Game page keeps one decimal. Leave it out to keep it.")] double? DisplaySeconds = null,
	[property: Description("True to start from the settings of a new project, as Restore Defaults does, and then apply the other values that are given. False by default.")] bool RestoreDefaults = false,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The splash screen of a project: its picture and the settings of <c>splash.xml</c>.</summary>
/// <param name="Changed">Whether a command wrote the settings.</param>
/// <param name="Picture">The picture.</param>
/// <param name="SettingsFile">The settings file.</param>
/// <param name="FileStatus">What the settings file is like.</param>
/// <param name="CanChangeSettings">Whether the settings can be written.</param>
/// <param name="TopBar">The bar at the top.</param>
/// <param name="BottomBar">The bar at the bottom.</param>
/// <param name="TextColor">The color of the text.</param>
/// <param name="Accent">The accent of the window.</param>
/// <param name="AllowedAccents">The accents that can be set.</param>
/// <param name="DisplaySeconds">How long the splash screen is shown.</param>
internal sealed record SplashSettingsAnswer(
	[property: Description("Whether the command wrote splash.xml; false for a read, and when the file says what was asked already.")] bool Changed,
	[property: Description("The picture of the splash screen, as game.changeSplash answers it.")] SplashAnswer Picture,
	[property: Description("The full path of splash.xml in the engine folder; it is made by the first change when the project has none.")] string SettingsFile,
	[property: Description("What splash.xml is like: Read, Missing (the defaults, and the first change makes the file), Unreadable or Invalid (the defaults are shown, and the file is never written over).")] string FileStatus,
	[property: Description("Whether the settings can be changed: the file is a settings file, or there is none.")] bool CanChangeSettings,
	[property: Description("The bar at the top.")] SplashBarSettings TopBar,
	[property: Description("The bar at the bottom.")] SplashBarSettings BottomBar,
	[property: Description("The color of the text, as #RRGGBB.")] string TextColor,
	[property: Description("The accent of the window.")] SplashAccent Accent,
	[property: Description("The accents that game.setSplashSettings takes.")] IReadOnlyList<SplashAccent> AllowedAccents,
	[property: Description("How long the splash screen is shown, in seconds.")] double DisplaySeconds);
