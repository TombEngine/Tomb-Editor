using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Commands.LevelBuild;
using TombEditor.Features.Dialogs.Operation;
using TombEditor.LevelBuild;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib.LevelData;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Level build group: the claim of the build commands of the File menu, and the undo step of what a build fills in the level settings.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelBuildCommandTests
{
    [TestMethod]
    public void TheGroupClaimsTheBuildCommandsOfTheFileMenu()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            InteractiveClaim.Verify<LevelBuildCommandContributor>(rig, ["BuildLevel", "BuildAndPlay", "BuildAndPlayPreview", "CheckLevel"]);
        });
    }

    [TestMethod]
    public void WhatBuildLevelOfTheMenuFillsIn_IsOneUndoStep()
    {
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "te-level-build-menu-" + Guid.NewGuid().ToString("N"))).FullName;
        string legacy = Path.Combine(folder, "TombEngine.exe");
        string upgraded = Path.Combine(folder, "Bin", Environment.Is64BitOperatingSystem ? "x64" : "x86", "TombEngine.exe");

        Directory.CreateDirectory(Path.GetDirectoryName(upgraded)!);
        Directory.CreateDirectory(Path.Combine(folder, "Data"));
        File.WriteAllText(upgraded, string.Empty);

        try
        {
            StaUiThread.Run(() =>
            {
                // The view of the build is a fake that closes at once, so nothing is compiled.
                using var services = new DialogServiceScope();
                using ServiceProvider provider = new ServiceCollection()
                    .AddDialogHost(static catalog => catalog.Add<OperationDialogWindowViewModel, ClosingView>())
                    .AddSingleton<ILocalizationService>(static _ => new LocalizationService())
                    .AddSingleton(services.Messages)
                    .BuildServiceProvider();

                ServiceLocator.Configure(provider);

                using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
                Workspace workspace = scenario.Workspace;
                LevelSettings settings = workspace.Level.Settings;

                settings.GameDirectory = folder;
                settings.GameExecutableFilePath = legacy;
                settings.GameLevelFilePath = Path.Combine(folder, "Data", "fixture.ten");

                _ = workspace.Get<LevelBuildDialogs>().Build(true, null);

                Assert.AreEqual(1, workspace.Undo.Bridge.History.UndoDescriptions.Count);
                Assert.AreEqual(upgraded, ExecutableOf(workspace));

                workspace.Undo.Undo();

                Assert.AreEqual(legacy, ExecutableOf(workspace));
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // The view of a dialog that the user closes as soon as it shows.
    private sealed class ClosingView : UserControl
    {
        public ClosingView()
            => Loaded += (_, _) => Dispatcher.BeginInvoke(() => Window.GetWindow(this)?.Close());
    }

    private static string ExecutableOf(Workspace workspace) => workspace.Level.Settings.MakeAbsolute(workspace.Level.Settings.GameExecutableFilePath);
}
