#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.UserPipes;
using SoundTool.Composition;
using SoundTool.Services;
using SoundTool.Settings;
using SoundTool.ViewModels;
using System;
using System.IO;
using TestSupport;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Tests;

/// <summary>
/// The composition root of SoundTool over fake dialogs and message boxes and settings in memory, with the file of the key bindings and the agent settings of the suite in a folder
/// of its own.
/// It must be built on the UI thread of the test application (<c>StaUiThread</c>), where the command host takes its dispatcher.
/// </summary>
internal sealed class SoundToolTestHost : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "soundtool-host-test-" + Guid.NewGuid().ToString("N"));

    public SoundToolTestHost(SoundToolSettings? settings = null, string? agentBridgeName = null, bool agentEnabled = false, bool realDialogs = false, ISoundToolSettingsStore? store = null)
    {
        Directory.CreateDirectory(_folder);

        Settings = new MemorySoundToolSettings(settings);
        KeyBindingsFile = Path.Combine(_folder, "SoundToolKeyBindings.json");
        AgentSettingsFile = Path.Combine(_folder, "AgentSettings.json");

        if (agentEnabled)
        {
            using var seed = new SuiteAgentSettingsStore(AgentSettingsFile);

            seed.Load();
            _ = seed.Update(AgentTools.SoundToolId, static current => current with { Enabled = true });
        }

        var services = new ServiceCollection();

        services.AddSingleton<IMessageService>(Messages);
        services.AddSingleton<IMessageBoxService>(Messages);
        if (!realDialogs)
            services.AddSingleton<ISoundToolDialogs>(Dialogs);
        services.AddSingleton<ISoundClipboard>(Clipboard);
        services.AddSingleton<ISoundPlayer>(Player);
        services.AddTransient<ILocalizationService, LocalizationService>();
        services.AddSingleton<IAgentApprovalPrompt>(Prompt);
        // The theme service that the program registers before the tool (WPFInitializer.InitializeWPF), which the real dialogs take: made when they are, with a theme store in memory.
        services.AddSingleton(static _ => ThemingTestHost.Create());
        AgentBridgeName = agentBridgeName ?? "t" + Guid.NewGuid().ToString("N")[..20];
        services.AddSoundTool(store ?? Settings, KeyBindingsFile, AgentBridgeName, AgentSettingsFile);

        // A dependency cycle through the factories of the program throws with its path instead of hanging the test run, as it hangs the start of the program.
        services.GuardFactoryCycles();

        Provider = services.BuildServiceProvider();
    }

    public TestDialogs Dialogs { get; } = new();

    public TestMessages Messages { get; } = new();

    public FakeSoundClipboard Clipboard { get; } = new();

    public FakeSoundPlayer Player { get; } = new();

    public FakeAgentPrompt Prompt { get; } = new();

    public MemorySoundToolSettings Settings { get; }

    public string KeyBindingsFile { get; }

    /// <summary>The agent settings of the suite of this host, which no other host shares.</summary>
    public string AgentSettingsFile { get; }

    public SuiteAgentSettingsStore AgentSettings => Provider.GetRequiredService<SuiteAgentSettingsStore>();

    public string AgentBridgeName { get; }

    /// <summary>The name of the pipe of the agent bridge, which has a name of its own for every host of a test.</summary>
    public string PipeName => UserPipeOperations.PipeName("nmcp", AgentBridgeName);

    public ServiceProvider Provider { get; }

    public MainViewModel ViewModel => Provider.GetRequiredService<MainViewModel>();

    public CommandHost Host => Provider.GetRequiredService<CommandHost>();

    /// <summary>Turns the switch of SoundTool on or off in the agent settings of the suite, as another tool or window would.</summary>
    public void SetAgentEnabled(bool enabled)
        => _ = AgentSettings.Update(AgentTools.SoundToolId, current => current with { Enabled = enabled });

    public void Dispose()
    {
        Provider.Dispose();

        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }
}
