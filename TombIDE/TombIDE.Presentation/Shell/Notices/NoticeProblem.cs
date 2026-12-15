using System.Collections.Generic;

namespace TombIDE.Presentation.Shell.Notices;

/// <summary>
/// One problem that a notice lists (design U20): a subject in semibold ("Size:"), the text, and the fixes, which are toolbar buttons directly under their own text so that they cannot be read
/// as the buttons of the problem next to it. The Problems tab of the Level Manager has the same row.
/// </summary>
/// <param name="Subject">What the problem is about ("Size", "Transparency").</param>
/// <param name="Text">What is wrong, and what the game accepts.</param>
/// <param name="Severity">How much the problem matters; it chooses the icon of the row.</param>
/// <param name="Fixes">The buttons that fix the problem, the first one being the one that "Fix Both and Use" applies; empty when the user has to choose another picture.</param>
public sealed record NoticeProblem(string Subject, string Text, NoticeSeverity Severity = NoticeSeverity.Warning, IReadOnlyList<NoticeAction>? Fixes = null)
{
	/// <summary>Gets the key of the icon of the row.</summary>
	public string IconKey => NoticeSeverities.GetIconKey(Severity);

	/// <summary>Gets a value indicating whether the problem has a subject.</summary>
	public bool HasSubject => Subject.Length > 0;

	/// <summary>Gets the fixes of the problem.</summary>
	public IReadOnlyList<NoticeAction> FixList => Fixes ?? [];

	/// <summary>Gets a value indicating whether the problem has a fix.</summary>
	public bool HasFix => FixList.Count > 0;
}
