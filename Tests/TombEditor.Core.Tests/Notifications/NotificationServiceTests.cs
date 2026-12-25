using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Collections.Concurrent;
using TombEditor.Composition;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.Notifications;

/// <summary>
/// The notifications of the program: what they announce on the messenger and on which thread, and that the whole program shares one, whichever level is open.
/// </summary>
[TestClass]
public sealed class NotificationServiceTests
{
    [TestMethod]
    public void EveryPostIsAnnouncedOnce_AlsoTheSameTextAgain()
    {
        var messenger = new StrongReferenceMessenger();
        var service = new NotificationService(messenger);
        List<NotificationPostedMessage> posted = Record<NotificationPostedMessage>(messenger);

        service.Notify("Clipboard contains no room data.", PopupType.Error);
        service.Notify("Clipboard contains no room data.", PopupType.Error);
        service.Notify("Properties applied.", PopupType.Info, showWhileInactive: true);

        CollectionAssert.AreEqual(
            new[]
            {
                new NotificationPostedMessage("Clipboard contains no room data.", PopupType.Error, false),
                new NotificationPostedMessage("Clipboard contains no room data.", PopupType.Error, false),
                new NotificationPostedMessage("Properties applied.", PopupType.Info, true)
            },
            posted);
    }

    [TestMethod]
    public void ClearingAnnouncesTheClear_AndPostsNothing()
    {
        var messenger = new StrongReferenceMessenger();
        var service = new NotificationService(messenger);
        List<NotificationPostedMessage> posted = Record<NotificationPostedMessage>(messenger);
        List<NotificationsClearedMessage> cleared = Record<NotificationsClearedMessage>(messenger);

        service.Clear();

        Assert.AreEqual(1, cleared.Count);
        Assert.AreEqual(0, posted.Count);
    }

    [TestMethod]
    public void AnEmptyTextIsRefused_BecauseClearingIsItsOwnCall()
    {
        var messenger = new StrongReferenceMessenger();
        var service = new NotificationService(messenger);
        List<NotificationPostedMessage> posted = Record<NotificationPostedMessage>(messenger);

        _ = Assert.ThrowsException<ArgumentException>(() => service.Notify(string.Empty, PopupType.Info));
        Assert.AreEqual(0, posted.Count);
    }

    [TestMethod]
    public void TheProgramHasOneNotificationService_WhichTheRootAndEveryLevelSessionShare()
    {
        using ServiceProvider services = new ServiceCollection().AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var host = services.GetRequiredService<ILevelSessionHost>();
        var fromRoot = services.GetRequiredService<INotificationService>();

        LevelSession first = host.Open(Level.CreateSimpleLevel());

        Assert.AreSame(fromRoot, first.Services.GetRequiredService<INotificationService>());

        LevelSession second = host.Open(Level.CreateSimpleLevel());
        List<NotificationPostedMessage> posted = Record<NotificationPostedMessage>(services.GetRequiredService<IMessenger>());

        Assert.IsTrue(first.IsClosed);
        Assert.AreSame(fromRoot, second.Services.GetRequiredService<INotificationService>());

        fromRoot.Notify("Level loaded.", PopupType.Info);

        Assert.AreEqual(1, posted.Count, "The notifications outlive the level that was open when they were resolved.");
    }

    [TestMethod]
    public void NotifyOrClear_PostsAText_AndClearsForAnEmptyOne()
    {
        var messenger = new StrongReferenceMessenger();
        var service = new NotificationService(messenger);
        List<NotificationPostedMessage> posted = Record<NotificationPostedMessage>(messenger);
        List<NotificationsClearedMessage> cleared = Record<NotificationsClearedMessage>(messenger);

        service.NotifyOrClear("Undo is blocked.", PopupType.Warning);
        service.NotifyOrClear(string.Empty, PopupType.Warning);
        service.NotifyOrClear(null, PopupType.Info, showWhileInactive: true);

        CollectionAssert.AreEqual(new[] { new NotificationPostedMessage("Undo is blocked.", PopupType.Warning, false) }, posted);
        Assert.AreEqual(2, cleared.Count);
    }

    [TestMethod]
    public void AMessageFromAnotherThreadIsAnnouncedOnTheUiThread_BeforeItsSenderGoesOn_AndIsDroppedAfterTheProgramEnded()
    {
        using var uiThread = new UiThread();
        using ServiceProvider services = new ServiceCollection().AddSingleton<IUiDispatcher>(uiThread).AddTombEditorMessenger().AddTombEditorNotifications().BuildServiceProvider();
        var service = services.GetRequiredService<INotificationService>();
        var threads = new List<int>();

        services.GetRequiredService<IMessenger>().Register<List<int>, NotificationPostedMessage>(threads, static (log, _) => log.Add(Environment.CurrentManagedThreadId));

        service.Notify("Exporting...", PopupType.Info);
        uiThread.Invoke(() => service.Notify("Clicked.", PopupType.Info));

        CollectionAssert.AreEqual(new[] { uiThread.Id, uiThread.Id }, threads);

        uiThread.Dispose();
        service.Notify("Exported.", PopupType.Info);

        Assert.AreEqual(2, threads.Count);
    }

    private static List<TMessage> Record<TMessage>(IMessenger messenger) where TMessage : class
    {
        var messages = new List<TMessage>();

        messenger.Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

        return messages;
    }

    // A thread that runs what it is given, one after the other, as the thread of a window does.
    private sealed class UiThread : IUiDispatcher, IDisposable
    {
        private readonly BlockingCollection<Task> _work = [];
        private readonly Thread _thread;

        public UiThread()
        {
            _thread = new Thread(() =>
            {
                foreach (Task task in _work.GetConsumingEnumerable())
                    task.RunSynchronously();
            })
            { IsBackground = true };

            _thread.Start();
        }

        public int Id => _thread.ManagedThreadId;

        public bool CheckAccess()
            => Environment.CurrentManagedThreadId == Id;

        public void VerifyAccess()
            => throw new NotSupportedException();

        public void Invoke(Action callback)
        {
            if (_work.IsAddingCompleted)
                throw new OperationCanceledException();

            var task = new Task(callback);

            _work.Add(task);
            task.GetAwaiter().GetResult();
        }

        public T Invoke<T>(Func<T> callback)
            => throw new NotSupportedException();

        public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
            => throw new NotSupportedException();

        public IDisposable Schedule(TimeSpan delay, Action callback)
            => throw new NotSupportedException();

        public void Dispose()
        {
            if (_work.IsAddingCompleted)
                return;

            _work.CompleteAdding();
            _thread.Join();
        }
    }
}
