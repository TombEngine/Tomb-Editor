using CommunityToolkit.Mvvm.Input;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Notices;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The one notice of the application (plan step 8.2d, design U20): a severity with its icon, the text, the buttons beside it, problems with their own fixes, and the footer. The notices of the
/// project and of the engine are made of it.
/// </summary>
[TestClass]
public class NoticeViewModelTests
{
	[TestMethod]
	public void EverySeverityHasItsIconAndTheStatusLinesUseTheSameMapping()
	{
		Assert.AreEqual("General/severity-info", NoticeSeverities.GetIconKey(NoticeSeverity.Information));
		Assert.AreEqual("General/severity-warning", NoticeSeverities.GetIconKey(NoticeSeverity.Warning));
		Assert.AreEqual("General/severity-error", NoticeSeverities.GetIconKey(NoticeSeverity.Error));
		Assert.AreEqual("General/severity-warning", new NoticeViewModel(NoticeSeverity.Warning, "Text").IconKey);
		Assert.AreEqual("General/severity-error", new NoticeProblem("Size", "Too big", NoticeSeverity.Error).IconKey);
	}

	[TestMethod]
	public void ANoticeHasATitleOnlyWhenItWasGivenOneAndProblemsOnlyWhenItListsThem()
	{
		var plain = new NoticeViewModel(NoticeSeverity.Information, "The text.");

		Assert.IsFalse(plain.HasTitle);
		Assert.IsFalse(plain.HasProblems);
		Assert.AreEqual(0, plain.Actions.Count);
		Assert.IsNull(plain.Link);
		Assert.IsFalse(plain.IsDismissed);

		var full = new NoticeViewModel(NoticeSeverity.Warning, "The text.")
		{
			Title = "Title",
			Problems = [new NoticeProblem("Size", "Too big", Fixes: [new NoticeAction("Resize", new RelayCommand(() => { }))])]
		};

		Assert.IsTrue(full.HasTitle);
		Assert.IsTrue(full.HasProblems);
		Assert.IsTrue(full.Problems[0].HasFix);
		Assert.IsTrue(full.Problems[0].HasSubject);
		Assert.IsFalse(new NoticeProblem(string.Empty, "Text").HasFix);
	}

	[TestMethod]
	public void TheDismissCommandHidesTheNoticeForTheSession()
	{
		var notice = new NoticeViewModel(NoticeSeverity.Information, "The text.");
		bool changed = false;

		notice.PropertyChanged += (_, e) => changed |= e.PropertyName == nameof(NoticeViewModel.IsDismissed);

		notice.DismissCommand.Execute(null);

		Assert.IsTrue(notice.IsDismissed);
		Assert.IsTrue(changed, "The view hides the notice when this changes.");
	}

	[TestMethod]
	public void TheConversionNoticeIsANoticeWithShowBackupAndDismiss()
	{
		bool shown = false;
		var notice = new ConversionNoticeViewModel("Title", "Body", "Show Backup", "Dismiss", () => shown = true);

		Assert.AreEqual(NoticeSeverity.Information, notice.Severity);
		Assert.AreEqual("Title", notice.Title);
		Assert.AreEqual("Body", notice.Message);
		CollectionAssert.AreEqual(new[] { "Show Backup", "Dismiss" }, notice.Actions.Select(static action => action.Label).ToArray());
		Assert.AreEqual("General/folder", notice.Actions[0].IconKey);

		notice.Actions[0].Command.Execute(null);

		Assert.IsTrue(shown);
		Assert.IsFalse(notice.IsDismissed, "Showing the backup does not dismiss the notice.");

		notice.Actions[1].Command.Execute(null);

		Assert.IsTrue(notice.IsDismissed);
	}

	[TestMethod]
	public void TheEngineNoticeIsAWarningOrInformationWithItsButtonAndItsLink()
	{
		var update = new EngineNoticeViewModel(isWarning: true, "An update is available.", new NoticeAction("Update Engine...", new RelayCommand(() => { }, () => false)));
		var legacy = new EngineNoticeViewModel(isWarning: false, "Legacy structure.", link: new NoticeAction("What does that mean?", new RelayCommand(() => { })));

		Assert.AreEqual(NoticeSeverity.Warning, update.Severity);
		Assert.AreEqual(1, update.Actions.Count);
		Assert.IsFalse(update.Actions[0].Command.CanExecute(null), "A blocked update has its button disabled.");
		Assert.AreEqual(NoticeSeverity.Information, legacy.Severity);
		Assert.AreEqual(0, legacy.Actions.Count);
		Assert.IsNotNull(legacy.Link);
	}
}
