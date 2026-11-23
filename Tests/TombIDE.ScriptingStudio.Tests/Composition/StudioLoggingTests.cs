using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NLog.Config;
using NLog.Targets;
using TombIDE.ScriptingStudio.Composition;

namespace TombIDE.ScriptingStudio.Tests.Composition;

[TestClass]
public class StudioLoggingTests
{
	private LoggingConfiguration? _previousConfiguration;
	private MemoryTarget _target = null!;

	[TestInitialize]
	public void SetUp()
	{
		_previousConfiguration = NLog.LogManager.Configuration;
		_target = new MemoryTarget("memory") { Layout = "${level:uppercase=true}|${logger}|${message}" };

		var configuration = new LoggingConfiguration();
		configuration.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, _target);
		NLog.LogManager.Configuration = configuration;
	}

	[TestCleanup]
	public void TearDown()
		=> NLog.LogManager.Configuration = _previousConfiguration;

	[TestMethod]
	public void LibraryWarning_ReachesTheNLogTarget()
	{
		using ServiceProvider provider = new ServiceCollection().AddStudioLogging().BuildServiceProvider();

		// What a Nickelony component does: it takes an ILogger<T> and logs a warning.
		ILogger<StudioLoggingTests> logger = provider.GetRequiredService<ILogger<StudioLoggingTests>>();
		logger.LogWarning("The settings file {File} could not be read.", "settings.json");
		NLog.LogManager.Flush();

		CollectionAssert.AreEqual(
			new[] { "WARN|" + typeof(StudioLoggingTests).FullName + "|The settings file settings.json could not be read." },
			_target.Logs.ToArray());
	}

	[TestMethod]
	public void MicrosoftLevelsBelowTheNLogRuleAreFilteredByNLog()
	{
		using ServiceProvider provider = new ServiceCollection().AddStudioLogging().BuildServiceProvider();

		provider.GetRequiredService<ILogger<StudioLoggingTests>>().LogDebug("Too detailed for the rule.");
		NLog.LogManager.Flush();

		Assert.AreEqual(0, _target.Logs.Count);
	}

	[TestMethod]
	public void ExceptionsAreLoggedWithTheirType()
	{
		using ServiceProvider provider = new ServiceCollection().AddStudioLogging().BuildServiceProvider();
		ILogger<StudioLoggingTests> logger = provider.GetRequiredService<ILogger<StudioLoggingTests>>();

		_target.Layout = "${level:uppercase=true}|${message}|${exception:format=Type}";
		logger.LogError(new InvalidOperationException("boom"), "Operation failed");
		NLog.LogManager.Flush();

		CollectionAssert.AreEqual(new[] { "ERROR|Operation failed|System.InvalidOperationException" }, _target.Logs.ToArray());
	}

	[TestMethod]
	public void AddStudioLogging_ReplacesOtherProviders()
	{
		var services = new ServiceCollection();
		services.AddLogging(builder => builder.AddProvider(NullLoggerProvider.Instance));
		services.AddStudioLogging();

		using ServiceProvider provider = services.BuildServiceProvider();
		var providers = provider.GetServices<ILoggerProvider>().Select(static p => p.GetType().Name).ToArray();

		CollectionAssert.AreEqual(new[] { "NLogLoggerProvider" }, providers);
	}
}
