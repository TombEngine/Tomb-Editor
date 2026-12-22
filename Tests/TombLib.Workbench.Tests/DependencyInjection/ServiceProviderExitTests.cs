using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.DependencyInjection;

/// <summary>
/// The end of the root service provider of an application at exit: the call comes from the UI thread after its message loop has ended, waits for the services that end
/// asynchronously, gives up on one that never ends, and never throws.
/// </summary>
[TestClass]
public sealed class ServiceProviderExitTests
{
    [TestMethod]
    public void TheExit_WaitsForAServiceThatEndsAsynchronously_OnAThreadWhoseContextIsNoLongerPumped()
    {
        var slow = new SlowService();
        var deadContext = new UnpumpedContext();
        ServiceProvider root = CreateRoot(services => services.AddSingleton(_ => slow));

        _ = root.GetRequiredService<SlowService>();

        SynchronizationContext? previous = SynchronizationContext.Current;
        bool ended;

        SynchronizationContext.SetSynchronizationContext(deadContext);

        try
        {
            ended = root.DisposeAtExit(TimeSpan.FromSeconds(5));

            Assert.AreSame(deadContext, SynchronizationContext.Current, "The context of the caller is put back.");
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        Assert.IsTrue(ended, "Every service ended in time.");
        Assert.IsTrue(slow.IsDisposed, "A service that resumes on the context it started on was waited for, although nothing runs what is posted to the context of the caller.");
        Assert.AreEqual(0, deadContext.Posts, "Nothing was posted to the context of the caller.");
    }

    [TestMethod]
    public void AServiceThatOnlyDisposesAsynchronously_IsDisposed()
    {
        var slow = new SlowService();
        ServiceProvider root = CreateRoot(services => services.AddSingleton(_ => slow));

        _ = root.GetRequiredService<SlowService>();

        Assert.IsTrue(root.DisposeAtExit(TimeSpan.FromSeconds(5)));
        Assert.IsTrue(slow.IsDisposed, "A synchronous disposal of the provider would refuse this service.");
    }

    [TestMethod]
    public void AServiceThatNeverEnds_IsLoggedAndGivenUpOn_WithinTheCap()
    {
        var log = new CapturingLoggerFactory();
        ServiceProvider root = CreateRoot(services =>
        {
            services.AddSingleton<ILoggerFactory>(log);
            services.AddSingleton(_ => new HangingService());
        });

        _ = root.GetRequiredService<HangingService>();

        var watch = Stopwatch.StartNew();
        bool ended = root.DisposeAtExit(TimeSpan.FromMilliseconds(200));

        watch.Stop();

        Assert.IsFalse(ended, "The service does not end, so the exit says that it gave up.");
        Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(3), "The exit waits for the cap and not for the service: " + watch.Elapsed);
        Assert.IsTrue(log.Logger.Warnings.Any(static warning => warning.Contains("did not end in time", StringComparison.Ordinal)), "The give-up is logged.");
    }

    [TestMethod]
    public void AServiceWhoseDisposalThrows_IsLoggedAndDoesNotReachTheCaller()
    {
        var log = new CapturingLoggerFactory();
        ServiceProvider root = CreateRoot(services =>
        {
            services.AddSingleton<ILoggerFactory>(log);
            services.AddSingleton(_ => new ThrowingService());
        });

        _ = root.GetRequiredService<ThrowingService>();

        bool ended = false;

        try
        {
            ended = root.DisposeAtExit(TimeSpan.FromSeconds(5));
        }
        catch (Exception exception)
        {
            Assert.Fail("The exit must not throw: " + exception);
        }

        Assert.IsFalse(ended, "A service that failed to end is a failed exit.");
        Assert.IsTrue(log.Logger.Warnings.Any(static warning => warning.Contains("failed to end", StringComparison.Ordinal)), "The failure is logged.");
    }

    private static ServiceProvider CreateRoot(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection();

        configure(services);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    // The context of a UI thread whose message loop has ended: what is posted to it never runs.
    private sealed class UnpumpedContext : SynchronizationContext
    {
        private int _posts;

        public int Posts => Volatile.Read(ref _posts);

        public override void Post(SendOrPostCallback d, object? state)
            => Interlocked.Increment(ref _posts);

        public override void Send(SendOrPostCallback d, object? state)
            => Interlocked.Increment(ref _posts);
    }

    private sealed class CapturingLoggerFactory : ILoggerFactory
    {
        public CapturingLogger<ServiceProviderExitTests> Logger { get; } = new();

        public void AddProvider(ILoggerProvider provider) { }

        public ILogger CreateLogger(string categoryName)
            => Logger;

        public void Dispose() { }
    }

    private sealed class SlowService : IAsyncDisposable
    {
        public bool IsDisposed { get; private set; }

        public async ValueTask DisposeAsync()
        {
            await Task.Delay(50).ConfigureAwait(true);

            IsDisposed = true;
        }
    }

    private sealed class HangingService : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
            => new(new TaskCompletionSource().Task);
    }

    private sealed class ThrowingService : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Task.Delay(10).ConfigureAwait(false);

            throw new InvalidOperationException("The service cannot end.");
        }
    }
}
