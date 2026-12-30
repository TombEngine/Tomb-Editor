using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using System.IO;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.LevelResources;
using TombEditor.Notifications;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombEditor.Undo;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.LevelResources;

/// <summary>The files of resources are read on a thread of their own, and everything that listens to the messages hears of them on the UI thread.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ResourceReplacementTests
{
    [TestMethod]
    public void AFileThatIsReplacedInTheBackground_IsAnnouncedOnTheUiThread_BeforeTheReplacementGoesOn()
        => StaUiThread.Run(() =>
        {
            DirectoryInfo folder = Directory.CreateTempSubdirectory("ResourceReplacementTests");
            ISettings settings = TestSettings.Quiet();
            using ServiceProvider services = new ServiceCollection().AddSingleton(settings).AddSingleton<IUiDispatcher>(UiDispatcher.FromCurrent()).AddLocatedDialogServices().AddTombEditorState()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            var context = new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher);
            using var workspace = new Workspace(services, Level.CreateSimpleLevel(), context);

            try
            {
                string path = Path.Combine(folder.FullName, "tiles.png");
                var texture = new LevelTexture(workspace.Level.Settings, Path.Combine(folder.FullName, "missing.png"));
                var heard = new List<string>();
                var threads = new HashSet<int>();
                var read = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                int readingThread = 0;

                ImageC.CreateNew(256, 256).SaveToFile(path);
                workspace.Level.Settings.Textures.Add(texture);
                workspace.Document.MarkSaved();

                void Hear(string name)
                {
                    lock (heard)
                    {
                        _ = threads.Add(Environment.CurrentManagedThreadId);
                        heard.Add(name);
                    }
                }

                workspace.Hear(change =>
                {
                    if (change is NotificationPostedMessage or LoadedTexturesChangedMessage or UnsavedChangesChangedMessage or UndoStackChangedMessage)
                        Hear(change.GetType().Name);
                });
                services.GetRequiredService<IMessenger>().Register<LevelTexture, LoadedTexturesChangedMessage>(texture, (_, _) => Hear(nameof(LoadedTexturesChangedMessage)));

                bool isStarted = workspace.Get<ResourceReplacement>().Replace(UndoTestSupport.Owner, workspace.Level.Settings, texture, path, () =>
                {
                    readingThread = Environment.CurrentManagedThreadId;

                    lock (heard)
                        read.SetResult([.. heard]);
                });

                Assert.IsTrue(isStarted);
                Assert.IsFalse(workspace.Undo.UndoPossible, "Undo waits for the files.");

                StaUiThread.Wait(read.Task, TimeSpan.FromSeconds(30));

                // The undo step comes from the thread that read the files, after them.
                KeyBindings.UiPump.WaitUntil(() => workspace.Undo.UndoPossible, "the undo step");

                Assert.AreNotEqual(Environment.CurrentManagedThreadId, readingThread);
                Assert.AreEqual(Environment.CurrentManagedThreadId, threads.Single(), "The listeners touch controls, which belong to the UI thread.");
                CollectionAssert.IsSubsetOf(
                    new[] { nameof(NotificationPostedMessage), nameof(UnsavedChangesChangedMessage), nameof(LoadedTexturesChangedMessage), nameof(LoadedTexturesChangedMessage) },
                    read.Task.Result,
                    "The thread that reads waits until every listener heard of the file.");
                Assert.IsNull(texture.LoadException);
                Assert.IsTrue(workspace.Document.HasUnsavedChanges);
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        });

    [TestMethod]
    public void AFileThatIsStillReadWhenAnotherLevelIsOpened_LeavesThatLevelAlone()
        => StaUiThread.Run(() =>
        {
            DirectoryInfo folder = Directory.CreateTempSubdirectory("ResourceReplacementTests");
            ISettings settings = TestSettings.Quiet();
            using ServiceProvider services = new ServiceCollection().AddSingleton(settings).AddSingleton<IUiDispatcher>(UiDispatcher.FromCurrent()).AddLocatedDialogServices().AddTombEditorState()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            using var workspace = new Workspace(services, Level.CreateSimpleLevel(), new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));

            try
            {
                string path = Path.Combine(folder.FullName, "tiles.png");
                var texture = new LevelTexture(workspace.Level.Settings, Path.Combine(folder.FullName, "missing.png"));
                var read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                int heard = 0;

                ImageC.CreateNew(256, 256).SaveToFile(path);
                workspace.Level.Settings.Textures.Add(texture);

                EditorUndoManager firstHistory = workspace.Undo;

                Assert.IsTrue(workspace.Get<ResourceReplacement>().Replace(UndoTestSupport.Owner, workspace.Level.Settings, texture, path, read.SetResult));

                // The thread that reads waits for this one to show its message, so the other level is opened before the file is read.
                workspace.Open(Level.CreateSimpleLevel());
                workspace.Document.MarkSaved();
                services.GetRequiredService<IMessenger>().Register<LevelTexture, LoadedTexturesChangedMessage>(texture, (_, _) => heard++);

                StaUiThread.Wait(read.Task, TimeSpan.FromSeconds(30));
                KeyBindings.UiPump.WaitUntil(firstHistory.EnsureNoResourceChangePending, "the end of the replacement");

                Assert.IsNull(texture.LoadException, "The file was read.");
                Assert.AreEqual(0, heard, "The open level has no new texture.");
                Assert.IsFalse(workspace.Document.HasUnsavedChanges);
                Assert.IsFalse(firstHistory.UndoPossible, "The history of the first level ended with it.");
                Assert.IsFalse(workspace.Undo.UndoPossible);
                Assert.IsTrue(workspace.Undo.EnsureNoResourceChangePending());
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        });
}
