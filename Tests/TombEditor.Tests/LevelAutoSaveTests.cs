using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TestSupport;
using TombEditor.AutoSave;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests;

/// <summary>The backups that the program writes while the level has unsaved changes.</summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelAutoSaveTests
{
    [TestMethod]
    public void ABackupIsWrittenBesideTheLevelOnceItHasUnsavedChanges_AndAnnouncedOnTheUiThread()
        => StaUiThread.Run(() =>
        {
            DirectoryInfo folder = Directory.CreateTempSubdirectory("LevelAutoSaveTests");
            ISettings settings = TestSettings.Create();
            using ServiceProvider services = new ServiceCollection().AddSingleton(settings).AddLocatedDialogServices().AddTombEditorState().AddTombEditorAutoSave()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            var announced = new TaskCompletionSource<(AutoSaveCompletedMessage Message, int Thread)>(TaskCreationOptions.RunContinuationsAsynchronously);

            try
            {
                Level level = Level.CreateSimpleLevel();

                level.Settings.LevelFilePath = Path.Combine(folder.FullName, "Level.prj2");
                _ = settings.SetAsync(GeneralSettings.AutoSaveIntervalSeconds, 1).Result;
                _ = services.GetRequiredService<LevelAutoSave>();
                _ = services.GetRequiredService<ILevelOpener>().Open(level);
                services.GetRequiredService<IMessenger>().Register<AutoSaveCompletedMessage>(announced, (_, message)
                    => announced.TrySetResult((message, Environment.CurrentManagedThreadId)));

                services.GetRequiredService<ILevelSessionHost>().Current!.Services.GetRequiredService<ILevelDocument>().MarkChanged();
                StaUiThread.Wait(announced.Task, TimeSpan.FromSeconds(30));

                (AutoSaveCompletedMessage message, int thread) = announced.Task.Result;

                Assert.IsNull(message.Error, message.Error?.ToString());
                Assert.IsTrue(File.Exists(message.FileName));
                Assert.AreEqual(folder.FullName, Path.GetDirectoryName(message.FileName), ignoreCase: true);
                Assert.AreEqual(Environment.CurrentManagedThreadId, thread, "The recipients touch controls, which belong to the UI thread.");
            }
            finally
            {
                services.Dispose();
                folder.Delete(recursive: true);
            }
        });
}
