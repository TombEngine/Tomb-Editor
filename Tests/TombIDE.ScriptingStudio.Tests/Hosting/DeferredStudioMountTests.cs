using TombIDE.Hosting;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The start of the main window after the TEN API files were generated (phase 10 part A review 4): a window that began to close meanwhile mounts nothing and shows no loading dialog, because the studio
/// was stopped and a mount on it throws inside the <c>async void</c> handler of the form.
/// </summary>
[TestClass]
public class DeferredStudioMountTests
{
	[TestMethod]
	public async Task TheStudioIsMounted_AndTheStartGoesOn_WhenTheWindowStaysOpen()
	{
		var steps = new List<string>();

		bool goOn = await DeferredStudioMount.RunAsync(isPending: true, () => Record(steps, "files"), () => steps.Add("mount"), () => false);

		Assert.IsTrue(goOn);
		CollectionAssert.AreEqual(new[] { "files", "mount" }, steps);
	}

	[TestMethod]
	public async Task AWindowThatBeganToCloseWhileTheFilesWereGenerated_MountsNothing_AndShowsNoLoading()
	{
		var steps = new List<string>();
		bool closing = false;

		bool goOn = await DeferredStudioMount.RunAsync(isPending: true, () =>
		{
			// The user closes the window (the gate agreed and stopped the studio) while the pool thread still writes the files.
			closing = true;

			return Record(steps, "files");
		}, () => steps.Add("mount"), () => closing);

		Assert.IsFalse(goOn);
		CollectionAssert.AreEqual(new[] { "files" }, steps, "A mount on a stopped studio throws ObjectDisposedException.");
	}

	[TestMethod]
	public async Task AStudioThatWasMountedAtOnce_OnlyChecksTheClosingBeforeTheLoading()
	{
		var steps = new List<string>();

		Assert.IsTrue(await DeferredStudioMount.RunAsync(isPending: false, () => Record(steps, "files"), () => steps.Add("mount"), () => false));
		Assert.IsFalse(await DeferredStudioMount.RunAsync(isPending: false, () => Record(steps, "files"), () => steps.Add("mount"), () => true));
		Assert.AreEqual(0, steps.Count, "Nothing is generated or mounted when the files were there.");
	}

	private static Task Record(List<string> steps, string step)
	{
		steps.Add(step);

		return Task.CompletedTask;
	}
}
