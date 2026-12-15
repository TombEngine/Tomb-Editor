using CommunityToolkit.Mvvm.ComponentModel;
using TombIDE.Core.EnginePackages;

namespace TombIDE.Presentation.ProjectSetup;

/// <summary>
/// A row of the engine list of New Project (design V03): the badge of the engine, its name and a muted tagline, and at the end the state of its package: Bundled, Installed, the size of the
/// download, or "Unavailable offline", which fades only the identity of the row.
/// </summary>
public sealed class EngineRowViewModel : ObservableObject
{
	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="offer">The engine and its package.</param>
	/// <param name="tagline">The one line under the name.</param>
	/// <param name="stateText">The state of the package.</param>
	/// <param name="aboutMarkdown">The "About this engine" text in Markdown.</param>
	public EngineRowViewModel(EngineOffer offer, string tagline, string stateText, string aboutMarkdown)
	{
		Offer = offer;
		Tagline = tagline;
		StateText = stateText;
		AboutMarkdown = aboutMarkdown;
	}

	/// <summary>Gets the engine and its package.</summary>
	public EngineOffer Offer { get; }

	/// <summary>Gets the display name of the engine.</summary>
	public string Name => Offer.Engine.DisplayName;

	/// <summary>Gets the name of the picture of the badge of the engine.</summary>
	public string BadgeKey => Offer.Engine.LevelBadge;

	/// <summary>Gets the one line under the name.</summary>
	public string Tagline { get; }

	/// <summary>Gets the state of the package at the end of the row.</summary>
	public string StateText { get; }

	/// <summary>Gets the "About this engine" text in Markdown: the manifest of the package, or the text that ships with the IDE.</summary>
	public string AboutMarkdown { get; }

	/// <summary>Gets a value indicating whether the package downloads when the project is created (the row shows the download glyph).</summary>
	public bool IsDownload => Offer.Availability == EngineAvailability.Download;

	/// <summary>Gets a value indicating whether a project of the engine cannot be created now: the row is faded.</summary>
	public bool IsUnavailable => !Offer.CanCreate;
}
