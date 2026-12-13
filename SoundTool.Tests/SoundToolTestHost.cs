#nullable enable

using Microsoft.Extensions.DependencyInjection;
using SoundTool.Composition;
using Nickelony.Toolkit.UserPipes;
using SoundTool.Services;
using SoundTool.Settings;
using SoundTool.ViewModels;
using System;
using System.IO;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Tests;

/// <summary>
/// The composition root of SoundTool over fake dialogs and message boxes and settings in memory, with the file of the key bindings in a folder of its own.
/// It must be built on the UI thread of the test application (<c>StaUiThread</c>), where the command host takes its dispatcher.
/// </summary>
internal sealed class SoundToolTestHost : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "soundtool-host-test-" + Guid.NewGuid().ToString("N"));

    public SoundToolTestHost(SoundToolSettings? settings = null, string? agentBridgeName = null)
    {
        Directory.CreateDirectory(_folder);

        Settings = new MemorySoundToolSettings(settings);
        KeyBindingsFile = Path.Combine(_folder, "SoundToolKeyBindings.json");

        var services = new ServiceCollection();

        services.AddSingleton<IMessageService>(Messages);
        services.AddSingleton<ISoundToolDialogs>(Dialogs);
        services.AddSingleton<ISoundClipboard>(Clipboard);
        services.AddSingleton<ISoundPlayer>(Player);
        services.AddTransient<ILocalizationService, LocalizationService>();
        services.AddSingleton<IAgentApprovalPrompt>(Prompt);
        AgentBridgeName = agentBridgeName ?? "t" + Guid.NewGuid().ToString("N")[..20];
        services.AddSoundTool(Settings, KeyBindingsFile, AgentBridgeName);

        Provider = services.BuildServiceProvider();
    }

    public TestDialogs Dialogs { get; } = new();

    public TestMessages Messages { get; } = new();

    public FakeSoundClipboard Clipboard { get; } = new();

    public FakeSoundPlayer Player { get; } = new();

    public FakeAgentPrompt Prompt { get; } = new();

    public MemorySoundToolSettings Settings { get; }

    public string KeyBindingsFile { get; }

    public string AgentBridgeName { get; }

    /// <summary>The name of the pipe of the agent bridge, which has a name of its own for every host of a test.</summary>
    public string PipeName => UserPipeOperations.PipeName("nmcp", AgentBridgeName);

    public ServiceProvider Provider { get; }

    public MainViewModel ViewModel => Provider.GetRequiredService<MainViewModel>();

    public CommandHost Host => Provider.GetRequiredService<CommandHost>();

    public void Dispose()
    {
        Provider.Dispose();

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }
}
