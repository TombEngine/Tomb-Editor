using System.Collections.Generic;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Game;

/// <summary>
/// The picture of the splash screen of the launcher, <c>splash.bmp</c> in the engine folder (plan step 8.2c, rules U04 and U05). Every project with a launcher has the slot; the slot is the
/// same kind of thing as the pictures of the engines, so the same services read it, check a picture for it, write it and remove it (<see cref="IImageSlotStore"/>), and the page
/// previews it with the bars of <c>splash.xml</c> around it.
/// </summary>
public static class SplashPicture
{
	/// <summary>The file name of the picture, in the engine folder.</summary>
	public const string FileName = "splash.bmp";

	/// <summary>The sizes that the launcher takes: the shape is always 2 to 1.</summary>
	public static readonly IReadOnlyList<ImageSize> Sizes = [new ImageSize(512, 256), new ImageSize(768, 384), new ImageSize(1024, 512)];

	/// <summary>
	/// The slot of the splash picture. A project may have no picture (then there is no splash: <see cref="ImageSlotStatus.NotSet"/>); a bitmap of one of the sizes is copied as it is, a
	/// PNG or a JPG is converted without asking, and a picture that is not 2 to 1 is fitted with black bars or filled by cropping its middle, the user's choice.
	/// </summary>
	public static readonly ImageSlot Slot = new()
	{
		Id = "splash",
		LabelKey = "Game.Splash.Picture",
		Locator = new FixedFileLocator(FileName),
		Rules = new ImageRules
		{
			NativeExtensions = [".bmp"],
			AcceptedExtensions = [".bmp", ".png", ".jpg", ".jpeg", ".tga"],
			ConvertTo = ImageConversion.Bitmap24,
			AllowedSizes = Sizes,
			OffersFill = true
		},
		MayBeNotSet = true
	};

	/// <summary>
	/// Tells whether the project has a splash screen to set up: it has a launcher.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns><see langword="false"/> for the legacy project structure, which has no launcher.</returns>
	public static bool IsSupported(Project project)
		=> project.FindProjectLauncher() is not null;
}
