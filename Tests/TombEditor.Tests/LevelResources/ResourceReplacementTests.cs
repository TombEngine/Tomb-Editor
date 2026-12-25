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
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.LevelResources;

/// <summary>The files of resources are read on a thread of their own, and everything that listens to the editor hears of them on the UI thread.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ResourceReplacementTests
{
    [TestMethod]
    public void AFileThatIsReplacedInTheBackground_IsAnnouncedOnTheUiThread_BeforeTheReplacementGoesOn()
        => StaUiThread.Run(() =>
        {
            Editor? previousEditor = Editor.Instance;
            DirectoryInfo folder = Directory.CreateTempSubdirectory("ResourceReplacementTests");
            ISettings settings = TestSettings.Quiet();
            using ServiceProvider services = new ServiceCollection().AddSingleton(settings).AddSingleton<IUiDispatcher>(UiDispatcher.FromCurrent()).AddTombEditorState()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            var context = new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher);
            using var editor = new Editor(context, settings, Level.CreateSimpleLevel(), EditorServices.From(services));

            try
            {
                string path = Path.Combine(folder.FullName, "tiles.png");
                var texture = new LevelTexture(editor.Level.Settings, Path.Combine(folder.FullName, "missing.png"));
                var heard = new List<string>();
                var threads = new HashSet<int>();
                var read = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                int readingThread = 0;

                ImageC.CreateNew(256, 256).SaveToFile(path);
                editor.Level.Settings.Textures.Add(texture);
                editor.HasUnsavedChanges = false;

                void Hear(string name)
                {
                    lock (heard)
                    {
                        _ = threads.Add(Environment.CurrentManagedThreadId);
                        heard.Add(name);
                    }
                }

                editor.EditorEventRaised += change =>
                {
                    if (change is Editor.MessageEvent or Editor.LoadedTexturesChangedEvent or Editor.HasUnsavedChangesChangedEvent or Editor.UndoStackChangedEvent)
                        Hear(change.GetType().Name);
                };
                services.GetRequiredService<IMessenger>().Register<LevelTexture, LoadedTexturesChangedMessage>(texture, (_, _) => Hear(nameof(LoadedTexturesChangedMessage)));

                bool isStarted = editor.Service<ResourceReplacement>().Replace(UndoTestSupport.Owner, editor.Level.Settings, texture, path, () =>
                {
                    readingThread = Environment.CurrentManagedThreadId;

                    lock (heard)
                        read.SetResult([.. heard]);
                });

                Assert.IsTrue(isStarted);
                Assert.IsFalse(editor.UndoManager.UndoPossible, "Undo waits for the files.");

                StaUiThread.Wait(read.Task, TimeSpan.FromSeconds(30));

                // The undo step comes from the thread that read the files, after them.
                KeyBindings.UiPump.WaitUntil(() => editor.UndoManager.UndoPossible, "the undo step");

                Assert.AreNotEqual(Environment.CurrentManagedThreadId, readingThread);
                Assert.AreEqual(Environment.CurrentManagedThreadId, threads.Single(), "The listeners touch controls, which belong to the UI thread.");
                CollectionAssert.IsSubsetOf(
                    new[] { nameof(Editor.MessageEvent), nameof(Editor.HasUnsavedChangesChangedEvent), nameof(LoadedTexturesChangedMessage), nameof(Editor.LoadedTexturesChangedEvent) },
                    read.Task.Result,
                    "The thread that reads waits until every listener heard of the file.");
                Assert.IsNull(texture.LoadException);
                Assert.IsTrue(editor.HasUnsavedChanges);
            }
            finally
            {
                Editor.Instance = previousEditor;
                folder.Delete(recursive: true);
            }
        });
}
