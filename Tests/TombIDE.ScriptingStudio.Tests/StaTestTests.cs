namespace TombIDE.ScriptingStudio.Tests;

[TestClass]
public class StaTestTests
{
	[TestMethod]
	public void Run_UsesAnStaThreadWithADispatcher()
	{
		ApartmentState? apartment = null;
		bool hasDispatcher = false;

		StaTest.Run(() =>
		{
			apartment = Thread.CurrentThread.GetApartmentState();
			hasDispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher is not null;
		});

		Assert.AreEqual(ApartmentState.STA, apartment);
		Assert.IsTrue(hasDispatcher);
	}

	[TestMethod]
	public void Run_RethrowsTheFailureOfTheBody()
		=> Assert.ThrowsException<InvalidOperationException>(() => StaTest.Run(() => throw new InvalidOperationException("boom")));
}
