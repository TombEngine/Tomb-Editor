#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SoundTool.Composition;
using SoundTool.Services;
using SoundTool.Settings;
using SoundTool.ViewModels;
using SoundTool.Views;
using System;
using System.IO;
using TestSupport;
using TombLib.Extensions.Hosting;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF.Dialogs;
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

    public SoundToolTestHost(SoundToolSettings? settings = null, bool realDialogs = false, ISoundToolSettingsStore? store = null, Action<IServiceCollection>? configure = null)
    {
        Directory.CreateDirectory(_folder);

        Settings = new MemorySoundToolSettings(settings);
        KeyBindingsFile = Path.Combine(_folder, "SoundToolKeyBindings.json");

        var services = new ServiceCollection();

        services.AddSingleton<IMessageService>(Messages);
        services.AddSingleton<IMessageBoxService>(Messages);
        if (!realDialogs)
            services.AddSingleton<ISoundToolDialogs>(Dialogs);
        services.AddSingleton<ISoundClipboard>(Clipboard);
        services.AddSingleton<ISoundPlayer>(Player);
        services.AddTransient<ILocalizationService, LocalizationService>();
        // The theme service that the program registers before the tool (WPFInitializer.InitializeWPF), which the real dialogs take: made when they are, with a theme store in memory.
        services.AddSingleton(static _ => ThemingTestHost.Create());

        // Without folders of its own, a host would look for the extensions of the user.
        configure?.Invoke(services);
        services.TryAddSingleton(new ExtensionEnvironment(SuiteUserData.SoundTool, "SoundTool", Path.Combine(_folder, "Extensions"), Path.Combine(_folder, "Data"), static () => "en"));
        services.AddDialogHost(static catalog => catalog.AddExtensionDialogs().Add<OptionsViewModel, OptionsWindow>());
        services.AddSoundTool(store ?? Settings, KeyBindingsFile);

        // A dependency cycle through the factories of the program throws with its path instead of hanging the test run, as it hangs the start of the program.
        services.GuardFactoryCycles();

        Provider = services.BuildServiceProvider();
    }

    public TestDialogs Dialogs { get; } = new();

    public TestMessages Messages { get; } = new();

    public FakeSoundClipboard Clipboard { get; } = new();

    public FakeSoundPlayer Player { get; } = new();

    public MemorySoundToolSettings Settings { get; }

    public string KeyBindingsFile { get; }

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

/// <summary>The short forms that the tests use to bring a catalog to a state.</summary>
internal static class MainViewModelTestExtensions
{
    /// <summary>Adds a sound and names it, as a user does with Add new sound info and the box of the name.</summary>
    public static SoundInfoViewModel CreateSound(this MainViewModel model, int id, string name)
    {
        var sound = model.CreateSound(id);

        sound.Name = name;

        return sound;
    }

    /// <summary>Selects the sound with an id, as a click on its row does.</summary>
    public static void SelectSound(this MainViewModel model, int id)
        => model.SelectedSound = model.FindSound(id);
}
