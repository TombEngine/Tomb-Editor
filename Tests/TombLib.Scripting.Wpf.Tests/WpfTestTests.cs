using System.Windows;
using TombEditor.Tests.ScriptingStudio;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The helper that runs the tests on an STA thread: what it makes of a failing body, a body that never ends and the application
/// of the process.
/// </summary>
[TestClass]
public class WpfTestTests
{
	[TestMethod]
	public void Run_RethrowsWhatTheBodyThrows()
	{
		InvalidOperationException thrown = Assert.ThrowsException<InvalidOperationException>(() => WpfTest.Run(static async () =>
		{
			await Task.Delay(10);

			throw new InvalidOperationException("from the body");
		}));

		Assert.AreEqual("from the body", thrown.Message);
	}

	[TestMethod]
	public void Run_ABodyThatNeverEnds_FailsInsteadOfHanging()
		=> Assert.ThrowsException<AssertFailedException>(() => WpfTest.Run(static () => new TaskCompletionSource().Task, TimeSpan.FromMilliseconds(300)));

	[TestMethod]
	public void Run_AcceptsTheApplicationOfTheProcessAndLeavesItRunningForTheNextTest()
	{
		Application? seen = null;

		WpfTest.Run(() => seen = WpfTestApplication.Ensure());
		WpfTest.Run(() => Assert.AreSame(seen, WpfTestApplication.Ensure()));

		Assert.IsNotNull(seen);
		Assert.IsTrue(seen.Dispatcher.Thread.IsAlive, "the application is not owned by the thread of the first test");
	}
}
