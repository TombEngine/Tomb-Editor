using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.ChangeReview;

/// <summary>
/// What the window of a review says about a change beside the change itself. Each text names who proposes it.
/// </summary>
/// <param name="Caption">The title of the window.</param>
/// <param name="Intro">What the user sees, and what applying it does.</param>
/// <param name="DescriptionLabel">The label in front of the description of the change.</param>
internal sealed record ChangeReviewTexts(string Caption, string Intro, string DescriptionLabel)
{
	/// <summary>
	/// Makes the texts for a proposal.
	/// </summary>
	/// <param name="localization">The texts of the studio.</param>
	/// <param name="proposer">Who proposes the change.</param>
	/// <param name="offersToSave">Whether the user can choose to have the files saved.</param>
	/// <returns>The texts.</returns>
	public static ChangeReviewTexts Create(ILocalizationService localization, string proposer, bool offersToSave)
		=> new(
			localization.Format("~TombIDE.ChangeReview.Caption", proposer),
			localization.Format(offersToSave ? "~TombIDE.ChangeReview.IntroWithSave" : "~TombIDE.ChangeReview.Intro", proposer),
			localization.Format("~TombIDE.ChangeReview.DescriptionLabel", proposer));
}
