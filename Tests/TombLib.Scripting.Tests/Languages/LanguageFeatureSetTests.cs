using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Tests.Languages;

[TestClass]
public class LanguageFeatureSetTests
{
	[TestMethod]
	public void FeatureSet_IsAsyncDisposable()
		=> Assert.IsTrue(typeof(IAsyncDisposable).IsAssignableFrom(typeof(ILanguageFeatureSet)));

	[TestMethod]
	public void FeatureSet_ExposesItsFeatures()
	{
		var features = new LanguageFeatures();
		var set = new LanguageFeatureSet(features);

		Assert.AreSame(features, set.Features);
	}

	[TestMethod]
	public async Task DisposeAsync_DisposesTheOwnedBackendsInReverseOrder()
	{
		var log = new List<string>();
		var set = new LanguageFeatureSet(LanguageFeatures.None, new AsyncBackend("first", log), new SyncBackend("second", log), new AsyncBackend("third", log));

		await set.DisposeAsync();

		CollectionAssert.AreEqual(new[] { "third", "second", "first" }, log);
	}

	[TestMethod]
	public async Task DisposeAsync_CalledTwice_DisposesOnce()
	{
		var log = new List<string>();
		var set = new LanguageFeatureSet(LanguageFeatures.None, new SyncBackend("only", log));

		await set.DisposeAsync();
		await set.DisposeAsync();

		CollectionAssert.AreEqual(new[] { "only" }, log);
	}

	[TestMethod]
	public async Task DisposeAsync_OneBackendFails_DisposesTheOthersAndReportsTheFailure()
	{
		var log = new List<string>();
		var set = new LanguageFeatureSet(LanguageFeatures.None, new SyncBackend("first", log), new FailingBackend(), new SyncBackend("third", log));

		AggregateException exception = await Assert.ThrowsExceptionAsync<AggregateException>(async () => await set.DisposeAsync());

		Assert.AreEqual(1, exception.InnerExceptions.Count);
		CollectionAssert.AreEqual(new[] { "third", "first" }, log);
	}

	[TestMethod]
	public void Constructor_OwnedBackendIsNotDisposable_Throws()
		=> Assert.ThrowsException<ArgumentException>(() => new LanguageFeatureSet(LanguageFeatures.None, new object()));

	private sealed class AsyncBackend(string name, List<string> log) : IAsyncDisposable
	{
		public async ValueTask DisposeAsync()
		{
			await Task.Yield();

			log.Add(name);
		}
	}

	private sealed class SyncBackend(string name, List<string> log) : IDisposable
	{
		public void Dispose() => log.Add(name);
	}

	private sealed class FailingBackend : IDisposable
	{
		public void Dispose() => throw new InvalidOperationException("Cannot dispose.");
	}
}
