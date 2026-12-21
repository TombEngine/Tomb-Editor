using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Infrastructure;

// The level document and the opener as the program registers them, over settings in memory (scope and build validation on), with a level opened through the opener.
internal sealed class DocumentsRig : IDisposable
{
    private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
    private readonly ServiceProvider _services;

    public DocumentsRig(Level? level = null)
    {
        var services = new ServiceCollection();

        services.AddSingleton(Settings);
        _services = services.AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorDocuments()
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

    // Records the messages of the document, the opener and the action, in the order in which they are sent.
    public List<object> RecordAll()
    {
        var messages = new List<object>();

        Register<UnsavedChangesChangedMessage>(messages);
        Register<LevelSettingsAppliedMessage>(messages);
        Register<LevelSettingsReplacedMessage>(messages);
        Register<LevelOpenedMessage>(messages);
        Register<ActionChangedMessage>(messages);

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
