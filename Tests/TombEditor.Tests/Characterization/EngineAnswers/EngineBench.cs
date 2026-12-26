using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Dialogs.Wpf;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Characterization.EngineAnswers;

/// <summary>
/// One editor for the engine answers: <see cref="Open"/> puts the fixture level of an engine into it, and the commands, the windows and the messages of the editor are asked on that level. It keeps
/// what the editor said and which dialog it tried to open, and gives the texts of the view models as their keys.
/// </summary>
/// <remarks>Used on one single-threaded apartment thread at a time, and disposed before the next test: the services and <see cref="Editor.Instance"/> belong to the process.</remarks>
internal sealed partial class EngineBench : IDisposable
{
    private readonly Editor? _previousEditor = Editor.Instance;
    private readonly IServiceProvider? _previousServices = ServiceLocator.Current;
    private readonly ISettings _settings = TestSettings.Quiet();
    private readonly GroupHostRig _rig;
    private readonly List<string> _said = [];
    private readonly List<string> _opened = [];

    /// <summary>Creates the bench, with the fixture level of TombEngine in the editor.</summary>
    public EngineBench()
    {
        if (AppLocalization.Instance.LanguageTag is null)
            _ = AppLocalization.Instance.LoadLanguage("en");

        NgCatalogLoader.EnsureLoaded();

        var messages = new Mock<IMessageService>();
        var dialogs = new Mock<IDialogService>();
        var pickers = new Mock<IColorPickerService>();

        messages.Setup(static service => service.ShowInformation(It.IsAny<string>(), It.IsAny<string>())).Callback<string, string>((message, _) => _said.Add(message));
        messages.Setup(static service => service.ShowError(It.IsAny<string>(), It.IsAny<string>())).Callback<string, string>((message, _) => _said.Add(message));
        pickers.Setup(static service => service.PickColor(It.IsAny<Vector3>(), It.IsAny<Action<Vector3>?>())).Callback<Vector3, Action<Vector3>?>((initial, _) =>
        {
            _opened.Add("the color picker");
            PickerStart = initial;
        }).Returns(() => PickedColor);

        // The trigger window is kept, for what it starts with.
        var views = new DialogViewLocator();

        _ = views.Register<TriggerWindowViewModel>(KeepingView, framed: false);

        // No dialog has a view here, so a dialog that the editor opens ends in an exception that names its view model.
        ServiceLocator.Configure(new ServiceCollection()
            .AddSingleton<ILocalizationService, TextKeys>()
            .AddSingleton(messages.Object)
            .AddSingleton(dialogs.Object)
            .AddSingleton(pickers.Object)
            .AddSingleton(new DialogHost(new DialogCatalog(), new DialogService(views, DialogHost.OwnerResolver, DialogHost.ServiceOptions)))
            .BuildServiceProvider());

        (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel(TRVersion.Game.TombEngine);

        Handles = handles;
        Editor = new Editor(new ImmediateSynchronizationContext(), _settings, level);

        Editor.EditorEventRaised += message =>
        {
            if (message is Editor.MessageEvent said)
                _said.Add(said.Message);
        };

        _rig = GroupHostRig.Create(Editor);
    }

    /// <summary>Gets the editor.</summary>
    public Editor Editor { get; }

    /// <summary>Gets the objects of the fixture level that is open.</summary>
    public FixtureHandles Handles { get; private set; }

    /// <summary>Gets the level that is open.</summary>
    public Level Level => Editor.Level;

    /// <summary>Gets the settings of the level that is open.</summary>
    public LevelSettings LevelSettings => Editor.Level.Settings;

    /// <summary>Gets the services of the command host.</summary>
    public IServiceProvider Services => _rig.Services;

    /// <summary>Gets the color that the last color picker started with.</summary>
    public Vector3? PickerStart { get; private set; }

    /// <summary>Gets or sets the color that the color picker answers, or <see langword="null"/> when the user cancels it; a new level clears it.</summary>
    public Vector3? PickedColor { get; set; }

    /// <summary>Gets the trigger window that the editor opened last.</summary>
    public TriggerWindowViewModel? TriggerWindow { get; private set; }

    /// <summary>Gets what the editor said since the level was opened: its messages.</summary>
    public IReadOnlyList<string> Said => _said;

    /// <summary>Opens a fresh fixture level of an engine; what an earlier question changed is gone.</summary>
    /// <param name="engine">The engine.</param>
    /// <param name="change">Changes the settings of the level before the editor sees it.</param>
    /// <returns>The bench.</returns>
    public EngineBench Open(TRVersion.Game engine, Action<LevelSettings>? change = null)
    {
        (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel(engine);

        change?.Invoke(level.Settings);
        Handles = handles;
        Editor.HasUnsavedChanges = false;
        Editor.Level = level;
        Editor.SelectRoom(handles.Hall);
        Editor.SelectedObject = null;
        PickerStart = null;
        PickedColor = null;
        TriggerWindow = null;
        Forget();

        return this;
    }

    /// <summary>Opens an existing level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The bench.</returns>
    public EngineBench Open(Level level)
    {
        Editor.Level = level;
        Forget();

        return this;
    }

    /// <summary>Sets a setting of the editor.</summary>
    /// <typeparam name="T">The type of the setting.</typeparam>
    /// <param name="setting">The setting.</param>
    /// <param name="value">The value.</param>
    /// <returns>The bench.</returns>
    public EngineBench With<T>(SettingDescriptor<T> setting, T value)
    {
        _settings.SetAsync(setting, value).Wait();

        return this;
    }

    /// <summary>Asks a question on a fresh level and with a setting of the editor that is taken back afterwards.</summary>
    /// <typeparam name="T">The type of the setting.</typeparam>
    /// <param name="setting">The setting.</param>
    /// <param name="value">The value during the question.</param>
    /// <param name="ask">The question.</param>
    /// <returns>The answer.</returns>
    public object? While<T>(SettingDescriptor<T> setting, T value, Func<object?> ask)
    {
        T previous = _settings.Get(setting);

        try
        {
            _ = With(setting, value);

            return ask();
        }
        finally
        {
            _ = With(setting, previous);
        }
    }

    /// <summary>Runs a command as an agent does.</summary>
    /// <param name="id">The command.</param>
    /// <param name="arguments">The arguments, or <see langword="null"/> for none.</param>
    /// <returns>Whether the command was accepted, with its message when it was not.</returns>
    public EngineAnswer Command(string id, object? arguments = null)
        => Answer(Run(id, arguments));

    /// <summary>Runs a command as an agent does and reads its result.</summary>
    /// <param name="id">The command.</param>
    /// <param name="arguments">The arguments, or <see langword="null"/> for none.</param>
    /// <param name="read">Reads the answer from the result.</param>
    /// <returns>The answer, or that the command was refused.</returns>
    public object? Result(string id, object? arguments, Func<JsonElement, object?> read)
    {
        CommandRunResult run = Run(id, arguments);

        return run.Outcome == CommandRunOutcome.Completed ? read(JsonSerializer.SerializeToElement(run.Value, CommandJson)) : Answer(run);
    }

    /// <summary>Runs a command as its menu item does.</summary>
    /// <param name="id">The command.</param>
    /// <returns>Whether the command ran, or what the editor said or opened instead.</returns>
    public EngineAnswer Press(string id)
        => Do(() =>
        {
            CommandRunResult run = _rig.Run(id);

            if (run.Outcome != CommandRunOutcome.Completed)
                throw run.Exception ?? new InvalidOperationException(run.Outcome + ": " + run.Message);
        });

    /// <summary>Does something in the editor and answers with what the editor said or opened.</summary>
    /// <param name="action">What is done.</param>
    /// <returns>The answer.</returns>
    public EngineAnswer Do(Action action)
    {
        Forget();

        try
        {
            action();
        }
        catch (Exception exception) when (OpenedDialog(exception) is { } dialog)
        {
            _opened.Add(dialog);
        }

        string[] details = [.. _said, .. _opened.Select(static name => "opens " + name)];

        return new EngineAnswer((_said.Count, _opened.Count) switch
        {
            (0, 0) => "done",
            (0, _) => "opens",
            (_, 0) => "says",
            _ => "says+open"
        }, details.Length == 0 ? null : string.Join("; ", details));
    }

    /// <summary>Gets the address of an object for a command.</summary>
    /// <param name="instance">The object, which stands in a room of the open level.</param>
    /// <returns>The address.</returns>
    public object Target(ObjectInstance instance)
    {
        IReadOnlyList<ObjectInstance> objects = ObjectList.Of(instance.Room);

        return new { room = Array.IndexOf(Level.Rooms, instance.Room), index = objects.ToList().IndexOf(instance), fingerprint = ObjectList.Fingerprint(objects) };
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _rig.Dispose();
        Editor.Dispose();
        Editor.Instance = _previousEditor!;

        if (_previousServices is not null)
            ServiceLocator.Configure(_previousServices);
        else
            typeof(ServiceLocator).GetProperty(nameof(ServiceLocator.Current))?.SetValue(null, null);
    }

    private static JsonSerializerOptions CommandJson { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    // A view that takes its view model and refuses to open.
    private UserControl KeepingView()
    {
        var view = new UserControl();

        view.DataContextChanged += (_, change) =>
        {
            TriggerWindow = change.NewValue as TriggerWindowViewModel;

            throw new InvalidOperationException($"No dialog view is registered for {typeof(TriggerWindowViewModel).FullName}, which the bench keeps.");
        };

        return view;
    }

    private void Forget()
    {
        _said.Clear();
        _opened.Clear();
    }

    private CommandRunResult Run(string id, object? arguments)
        => _rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(id, arguments is null ? null : JsonSerializer.Serialize(arguments, CommandJson))).GetAwaiter().GetResult();

    private static EngineAnswer Answer(CommandRunResult run)
        => run.Outcome switch
        {
            CommandRunOutcome.Completed => new EngineAnswer("accepted"),
            CommandRunOutcome.Unavailable => new EngineAnswer("refused", run.Message),
            CommandRunOutcome.InvalidArguments => new EngineAnswer("arguments", run.Message),
            _ => new EngineAnswer(run.Outcome.ToString(), run.Message ?? run.Exception?.Message)
        };

    private static string? OpenedDialog(Exception exception)
        => DialogWithoutView().Match(exception.Message) is { Success: true } dialog ? dialog.Groups["type"].Value.Split('.')[^1].Replace("ViewModel", string.Empty, StringComparison.Ordinal) : null;

    [GeneratedRegex(@"^No dialog view is registered for (?<type>[\w.]+),")]
    private static partial Regex DialogWithoutView();

    // Every text of a view model is its key, so the table names the text and not its wording.
    private sealed class TextKeys : ILocalizationService
    {
        public string? NamespaceName => null;

        public string? ComponentName => null;

        public string this[string key] => key;

        public ILocalizationService WithKeysFor(System.ComponentModel.INotifyPropertyChanged viewModel)
            => this;

        public bool TryGet(string key, out string value)
        {
            value = key;

            return true;
        }

        public string Format(string key, params object[] args)
            => key + "(" + string.Join(", ", args.Select(static argument => Convert.ToString(argument, CultureInfo.InvariantCulture))) + ")";
    }
}
