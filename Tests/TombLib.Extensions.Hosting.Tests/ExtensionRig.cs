using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// A program with an empty folder of extensions, which keeps the settings and the messages in the memory.
/// </summary>
internal sealed class ExtensionRig : IDisposable
{
    private readonly ServiceProvider _program;

    public ExtensionRig(string? language = "en", string? dataFolder = null)
    {
        Environment = new(ExtensionFolder.Program, "Test Program", Extensions.Path, dataFolder ?? Path.Combine(Extensions.Path, "Data"), () => language) { SuppliedFolder = Supplied.Path };

        _program = new ServiceCollection()
            .AddSingleton(Environment)
            .AddSingleton<ILoggerFactory>(Log)
            .AddSingleton<IExtensionMessages>(Messages)
            .AddSingleton<IExtensionSettings>(Settings)
            .AddExtensionHosting()
            .BuildServiceProvider();
    }

    public ExtensionFolder Extensions { get; } = new();

    /// <summary>Gets the extensions that come with the program.</summary>
    public ExtensionFolder Supplied { get; } = new();

    public ExtensionEnvironment Environment { get; }

    public RecordedMessages Messages { get; } = new();

    public RecordedLog Log { get; } = new();

    public MemorySettings Settings { get; } = new();

    public ExtensionHost Host => Get<ExtensionHost>();

    /// <summary>Gets the titles of the commands of the extensions that run.</summary>
    public string[] Titles => [.. Host.Running.SelectMany(static extension => extension.Commands).Select(static command => command.Title)];

    /// <summary>Gets a service of the program.</summary>
    public T Get<T>()
        where T : notnull
        => _program.GetRequiredService<T>();

    /// <summary>Turns on the extensions with the given names and starts them.</summary>
    public async Task StartAsync(params string[] ids)
    {
        await Settings.SetTurnedOnAsync(ids);
        Host.Find();
        await Host.StartAsync();
    }

    public void Dispose()
    {
        _program.Dispose();
        Extensions.Dispose();
        Supplied.Dispose();
    }

    internal sealed class RecordedMessages : IExtensionMessages
    {
        public event Action? Shown;

        public List<(string Text, MessageKind Kind)> All { get; } = [];

        public void Show(string text, MessageKind kind = MessageKind.Information)
        {
            All.Add((text, kind));
            Shown?.Invoke();
        }
    }

    internal sealed class MemorySettings : IExtensionSettings
    {
        private IReadOnlyDictionary<string, string> _options = new Dictionary<string, string>();

        public event Action? OptionsChanged;

        public event Action? HiddenStatusItemsChanged;

        public IReadOnlyList<string> TurnedOn { get; private set; } = [];

        public IReadOnlyList<string> HiddenStatusItems { get; private set; } = [];

        public IReadOnlyDictionary<string, string> Options
        {
            get => _options;
            set
            {
                _options = value;
                OptionsChanged?.Invoke();
            }
        }

        public Task SetHiddenStatusItemsAsync(IReadOnlyList<string> ids)
        {
            HiddenStatusItems = ids;
            HiddenStatusItemsChanged?.Invoke();

            return Task.CompletedTask;
        }

        public Task SetTurnedOnAsync(IReadOnlyList<string> ids)
        {
            TurnedOn = ids;

            return Task.CompletedTask;
        }

        /// <summary>Gets or sets what keeps the options from being written.</summary>
        public Exception? Failure { get; set; }

        public Task ChangeOptionsAsync(Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>> change)
        {
            if (Failure is not null)
                return Task.FromException(Failure);

            Options = change(Options);

            return Task.CompletedTask;
        }
    }
}
