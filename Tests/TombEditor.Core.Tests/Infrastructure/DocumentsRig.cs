using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Infrastructure;

// The level document and the opener as the program registers them, over settings in memory (scope and build validation on), with a level opened through the opener.
internal sealed class DocumentsRig : IDisposable
{
    private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
    private readonly ServiceProvider _services;

    public DocumentsRig(Level? level = null, IUiDispatcher? dispatcher = null)
    {
        var services = new ServiceCollection();

        if (dispatcher is not null)
            services.AddSingleton(dispatcher);

        services.AddSingleton(Settings);
        _services = services.AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport()
            .AddTombEditorLighting().AddTombEditorDocuments()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        Host = _services.GetRequiredService<ILevelSessionHost>();
        Opener = _services.GetRequiredService<ILevelOpener>();
        Modes = _services.GetRequiredService<IModeService>();
        _ = Opener.Open(level ?? Level.CreateSimpleLevel());
    }

    public ISettings Settings => _settingsHost.Settings;

    public ILevelSessionHost Host { get; }

    public ILevelOpener Opener { get; }

    public IModeService Modes { get; }

    public IMessenger Messenger
        => _services.GetRequiredService<IMessenger>();

    public ILevelDocument Document
        => Host.Current!.Services.GetRequiredService<ILevelDocument>();

    public ISelectionService Selection
        => Host.Current!.Services.GetRequiredService<ISelectionService>();

    public List<TMessage> Record<TMessage>() where TMessage : class
    {
        var messages = new List<TMessage>();

        Messenger.Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

        return messages;
    }

    // Records the messages that the document and the opener send, the one of the action and those of the services that they ask, in the order in which they are sent.
    public List<object> RecordAll()
    {
        var messages = new List<object>();

        Register<UnsavedChangesChangedMessage>(messages);
        Register<LevelSettingsAppliedMessage>(messages);
        Register<LevelSettingsReplacedMessage>(messages);
        Register<LevelOpenedMessage>(messages);
        Register<ActionChangedMessage>(messages);
        Register<RoomSelectionChangedMessage>(messages);
        Register<CameraResetMessage>(messages);
        Register<RoomsRelitMessage>(messages);
        Register<LevelFileNameChangedMessage>(messages);
        Register<RoomListChangedMessage>(messages);
        Register<ObjectChangedMessage>(messages);
        Register<LoadedImportedGeometriesChangedMessage>(messages);
        Register<LoadedTexturesChangedMessage>(messages);
        Register<LoadedWadsChangedMessage>(messages);
        Register<LoadedSoundCatalogsChangedMessage>(messages);
        Register<AnimatedTexturesChangedMessage>(messages);
        Register<MergedStaticsChangedMessage>(messages);
        Register<GameVersionChangedMessage>(messages);

        return messages;
    }

    // Records every change of the level (ILevelChange), in the order in which they are announced.
    public List<object> RecordEveryChange()
    {
        var messages = new List<object>();

        Register<ObjectChangedMessage>(messages);
        Register<RoomListChangedMessage>(messages);
        Register<RoomPropertiesChangedMessage>(messages);
        Register<RoomSectorPropertiesChangedMessage>(messages);
        Register<RoomGeometryChangedMessage>(messages);
        Register<RoomTextureChangedMessage>(messages);
        Register<RoomPositionChangedMessage>(messages);
        Register<LoadedWadsChangedMessage>(messages);
        Register<LoadedSoundCatalogsChangedMessage>(messages);
        Register<LoadedTexturesChangedMessage>(messages);
        Register<LoadedImportedGeometriesChangedMessage>(messages);
        Register<LoadedScriptsChangedMessage>(messages);
        Register<AnimatedTexturesChangedMessage>(messages);
        Register<TextureSoundsChangedMessage>(messages);
        Register<BumpmapsChangedMessage>(messages);
        Register<EventSetsChangedMessage>(messages);
        Register<MergedStaticsChangedMessage>(messages);
        Register<GameVersionChangedMessage>(messages);

        return messages;
    }

    public void Dispose()
    {
        _services.Dispose();
        _settingsHost.Dispose();
    }

    private void Register<TMessage>(List<object> messages) where TMessage : class
        => Messenger.Register<List<object>, TMessage>(messages, static (log, message) => log.Add(message));
}
