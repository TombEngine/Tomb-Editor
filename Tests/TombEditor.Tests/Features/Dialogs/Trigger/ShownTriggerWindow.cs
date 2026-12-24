using System.Windows;
using System.Windows.Threading;
using DarkUI.WPF.CustomControls;
using Moq;
using Nickelony.Toolkit.Dialogs;
using TestSupport;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.Dialogs.Trigger;

/// <summary>The trigger window of a level, shown, with the values of its six fields.</summary>
internal sealed class ShownTriggerWindow : IDisposable
{
    /// <summary>The names of the six fields, in the order that the window fills them.</summary>
    public static readonly string[] Fields = ["paramTriggerType", "paramPlugin", "paramTargetType", "paramTarget", "paramTimer", "paramExtra"];

    private readonly Window _window;
    private readonly TriggerWindow _view = new();

    private ShownTriggerWindow(Level level, TriggerInstance trigger)
    {
        Level = level;
        ViewModel = new TriggerWindowViewModel(trigger, level, new Mock<IDialogService>().Object, new Mock<IMessageService>().Object, new LocalizationService());
        _view.DataContext = ViewModel;
        _window = new Window { Content = _view, Width = 800, Height = 400, Left = 20, Top = 20, WindowStartupLocation = WindowStartupLocation.Manual };
        _window.Show();
        Settle();

        foreach (string field in Fields)
            this[field].ParameterChanged += (_, _) => Changes.Add($"{field} = {this[field].Parameter}");
    }

    /// <summary>Gets the level of the window.</summary>
    public Level Level { get; }

    /// <summary>Gets the view model of the window.</summary>
    public TriggerWindowViewModel ViewModel { get; }

    /// <summary>Gets every change of a field, in order.</summary>
    public List<string> Changes { get; } = [];

    /// <summary>Gets the values of the fields: a number as its key, anything else as its text.</summary>
    public string State => string.Join(" | ", Fields.Select(field => this[field].Parameter switch
    {
        null => "-",
        TriggerParameterUshort number => number.Key.ToString(),
        { } other => other.ToString()
    }));

    public TriggerParameterView this[string field] => (TriggerParameterView)_view.FindName(field);

    public SearchableComboBox List(string field) => (SearchableComboBox)this[field].FindName("comboPart");

    public bool HasList(string field) => List(field) is { Visibility: Visibility.Visible, Items.Count: > 0 };

    public void Choose(TriggerType type, TriggerTargetType targetType)
    {
        this["paramTriggerType"].Parameter = new TriggerParameterUshort((ushort)type);

        if (type != TriggerType.ConditionNg)
            this["paramTargetType"].Parameter = new TriggerParameterUshort((ushort)targetType);

        Changes.Clear();
    }

    /// <summary>Puts the last entry into the fields that depend on the leading one: a value that few other entries allow.</summary>
    public void ChooseLastEntries(string leading)
    {
        foreach (string field in new[] { "paramTarget", "paramTimer", "paramExtra" }.Where(field => field != leading && HasList(field)))
            this[field].Parameter = (ITriggerParameter)List(field).Items[^1]!;

        Changes.Clear();
    }

    /// <summary>Runs a test on the window of a new trigger of a fresh TRNG level, on the UI thread.</summary>
    public static void Run(Action<ShownTriggerWindow> test)
        => Run(TRVersion.Game.TRNG, new TriggerInstance(new RectangleInt2(1, 1, 1, 1)), test);

    /// <summary>Runs a test on the window of a trigger of a fresh level, on the UI thread.</summary>
    public static void Run(TRVersion.Game version, TriggerInstance trigger, Action<ShownTriggerWindow> test)
        => StaUiThread.Run(() =>
        {
            NgCatalogLoader.EnsureLoaded();

            using var rig = SurfaceRig.Create();
            using var window = new ShownTriggerWindow(FixtureLevel.CreateLevel(version).Level, trigger);

            test(window);
        });

    /// <summary>Waits until the window has nothing more to do.</summary>
    public static void Settle()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

    public void Dispose()
        => _window.Close();
}
