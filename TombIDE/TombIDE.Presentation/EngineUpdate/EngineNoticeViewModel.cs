using System.Linq;
using TombIDE.Presentation.Shell.Notices;

namespace TombIDE.Presentation.EngineUpdate;

/// <summary>
/// A notice of the Level Manager about the engine of the project (design V09, [LEVEL-BANNER]): an outdated engine with the button that opens Update Engine, an engine that is newer than this
/// TombIDE, or the note that the project has a legacy structure. It is a <see cref="NoticeViewModel"/>, so it shows in the notice that every page shares (design U20).
/// </summary>
public sealed class EngineNoticeViewModel : NoticeViewModel
{
	/// <summary>
	/// Creates the notice.
	/// </summary>
	/// <param name="isWarning">Whether the notice is a warning, as opposed to information.</param>
	/// <param name="text">The sentence.</param>
	/// <param name="action">The button after the sentence (Update Engine...), or <see langword="null"/> for a notice without one. A command that cannot run disables the button.</param>
	/// <param name="link">The link under the sentence, or <see langword="null"/>.</param>
	/// <param name="hideAction">The button that hides the notice for the version that it offers (Don't Show Again), or <see langword="null"/>; it comes after <paramref name="action"/>.</param>
	public EngineNoticeViewModel(bool isWarning, string text, NoticeAction? action = null, NoticeAction? link = null, NoticeAction? hideAction = null)
		: base(isWarning ? NoticeSeverity.Warning : NoticeSeverity.Information, text)
	{
		Actions = [.. new[] { action, hideAction }.OfType<NoticeAction>()];
		Link = link;
		AutomationId = "EngineNotice";
	}
}
