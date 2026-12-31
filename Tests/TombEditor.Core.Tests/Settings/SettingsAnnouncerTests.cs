using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombEditor.Composition;
using TombEditor.Modes;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Settings;

/// <summary>
/// The announcement of applied settings: the services of the open level hear them before the views, the mode service has restored the tool by then, and the lighting of the rooms
/// follows the quality of the light preview after the views heard them.
/// </summary>
[TestClass]
public sealed class SettingsAnnouncerTests
{
    [TestMethod]
    public void TheServicesOfTheLevelHearTheSettingsFirst_ThenTheViewsWithTheToolRestored_AndTheLightsFollowLast()
    {
        using TombEditorSettingsHost settingsHost = TombEditorSettingsHost.CreateInMemory();
        using ServiceProvider services = CreateServices(settingsHost);
        var messenger = services.GetRequiredService<IMessenger>();
        var modes = services.GetRequiredService<IModeService>();
        Level level = Level.CreateSimpleLevel();
        LevelSession session = services.GetRequiredService<ILevelSessionHost>().Open(level);
        var service = new object();
        var view = new object();
        var heard = new List<string>();

        level.Rooms[0].RebuildLighting(highQualityLighting: false);
        messenger.Register<object, SettingsAppliedMessage>(view, (_, message) => heard.Add($"view {modes.Tool.Tool} {level.Rooms[0].PendingRelight} {message.UpdateLayout}"));
        messenger.RegisterInSession<object, SettingsAppliedMessage>(service, session, (_, _) => heard.Add("service"));
        _ = settingsHost.Settings.SetAsync(ViewportSettings.HighQualityLightPreview, true).Result;
        _ = settingsHost.Settings.SetAsync(UiStateSettings.LastGeometryTool, ToolState.From(new EditorTool { Tool = EditorToolType.Smooth })).Result;

        services.GetRequiredService<ISettingsAnnouncer>().AnnounceApplied(updateLayout: true);

        CollectionAssert.AreEqual(new[] { "service", "view Smooth False True" }, heard);
        Assert.IsTrue(level.Rooms[0].PendingRelight, "Another quality of the light preview lights the rooms again.");
    }

    [TestMethod]
    public void EveryAnnouncementIsMadeOnTheUiThread_AndTheStepHeightAndTheObjectBrushApplyNoSettings()
    {
        using var uiThread = new UiThread();
        using TombEditorSettingsHost settingsHost = TombEditorSettingsHost.CreateInMemory();
        using ServiceProvider services = CreateServices(settingsHost, uiThread);
        var messenger = services.GetRequiredService<IMessenger>();
        var announcer = services.GetRequiredService<ISettingsAnnouncer>();
        var view = new object();
        var heard = new List<object>();
        var threads = new HashSet<int>();

        void Hear(object message)
        {
            heard.Add(message);
            _ = threads.Add(Environment.CurrentManagedThreadId);
        }

        messenger.Register<object, SettingsAppliedMessage>(view, (_, message) => Hear(message));
        messenger.Register<object, StepHeightChangedMessage>(view, (_, message) => Hear(message));
        messenger.Register<object, ObjectBrushSettingsChangedMessage>(view, (_, message) => Hear(message));

        announcer.AnnounceStepHeight(64, 128);
        announcer.AnnounceObjectBrush();
        announcer.AnnounceApplied();

        CollectionAssert.AreEqual(new object[] { new StepHeightChangedMessage(64, 128), new ObjectBrushSettingsChangedMessage(), new SettingsAppliedMessage(false, false, false) }, heard);
        CollectionAssert.AreEqual(new[] { uiThread.Id }, threads.ToArray());
    }

    [TestMethod]
    public void BeforeTheFirstLevel_TheViewsStillHearTheSettings()
    {
        using TombEditorSettingsHost settingsHost = TombEditorSettingsHost.CreateInMemory();
        using ServiceProvider services = CreateServices(settingsHost);
        var view = new List<SettingsAppliedMessage>();

        services.GetRequiredService<IMessenger>().Register<List<SettingsAppliedMessage>, SettingsAppliedMessage>(view, static (log, message) => log.Add(message));
        services.GetRequiredService<ISettingsAnnouncer>().AnnounceApplied(updateKeyboardShortcuts: true);

        CollectionAssert.AreEqual(new[] { new SettingsAppliedMessage(UpdateKeyboardShortcuts: true, UpdateLayout: false, UpdateToolbarLayout: false) }, view);
    }

    private static ServiceProvider CreateServices(TombEditorSettingsHost settingsHost, IUiDispatcher? dispatcher = null)
    {
        var services = new ServiceCollection();

        if (dispatcher is not null)
            services.AddSingleton(dispatcher);

        return services.AddSingleton(settingsHost.Settings).AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes()
            .AddTombEditorLighting().AddTombEditorSettingsAnnouncer()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
