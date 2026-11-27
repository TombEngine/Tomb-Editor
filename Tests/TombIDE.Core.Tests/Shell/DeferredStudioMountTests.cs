using TombIDE.Presentation.Shell.Studio;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The deferred mount of the studio (plan step 4.8, ported from the tests of the old IDE): the studio mounts after the files are made, and never into a session that is closing.
/// </summary>
[TestClass]
public class DeferredStudioMountTests
{
	[TestMethod]
	public async Task WhenTheFilesWereMissingItWaitsForThemAndThenMounts()
	{
		var order = new List<string>();

		bool goOn = await DeferredStudioMount.RunAsync(
			isPending: true,
			async () =>
			{
				await Task.Yield();
				order.Add("files");
			},
			() => order.Add("mount"),
			() => false);

		Assert.IsTrue(goOn);
		CollectionAssert.AreEqual(new[] { "files", "mount" }, order);
	}

	[TestMethod]
	public async Task WhenTheFilesAreThereItMountsNothingAndGoesOn()
	{
		bool goOn = await DeferredStudioMount.RunAsync(
			isPending: false,
			() => throw new AssertFailedException("Nothing to make."),
			() => throw new AssertFailedException("Mounted by someone else."),
			() => false);

		Assert.IsTrue(goOn);
	}

	[TestMethod]
	public async Task ACloseThatBeganWhileTheFilesWereMadeMountsNothingAndStopsTheStart()
	{
		bool closing = false;
		bool mounted = false;

		bool goOn = await DeferredStudioMount.RunAsync(
			isPending: true,
			() =>
			{
				closing = true;

				return Task.CompletedTask;
			},
			() => mounted = true,
			() => closing);

		Assert.IsFalse(goOn);
		Assert.IsFalse(mounted);
	}

	[TestMethod]
	public async Task ACloseThatBeganBeforeTheStartStopsItEvenWhenNothingIsPending()
	{
		Assert.IsFalse(await DeferredStudioMount.RunAsync(isPending: false, () => Task.CompletedTask, () => { }, () => true));
	}
}
