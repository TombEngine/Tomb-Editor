using System.Globalization;
using System.Windows;
using DarkUI.WPF.CustomControls;
using Moq;
using Nickelony.Toolkit.Dialogs;
using TestSupport;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.NG;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Characterization.EngineAnswers;

/// <summary>
/// What the trigger window shows and makes for each engine, as one golden table: the kind and the entries of each of its six fields, what a value that a field does not take turns into, the line for the
/// script, and the trigger that OK writes. The flip effects, actions and conditions are asked number by number and held in families of ten, so a failure names the engine and the ten.
/// </summary>
/// <remarks>
/// <para>
/// Each number is reached from one that has no fields, because the fields of the window keep a list of several parts when the next number has such a list too.
/// </para>
/// <para>
/// A list is held by the checksum of its entries in the order of their code points, and beside it stands how the window ordered them, because the order of a sorted list depends on the platform. For
/// the same reason the test picks the entries itself, and only says that a field fell back to the first entry of its list.
/// </para>
/// </remarks>
[TestClass]
[DoNotParallelize]
public class EngineTriggerWindowTests
{
    private static readonly TriggerParameterUshort s_plugin = new(TriggerLevel.PluginNumber);

    [TestMethod]
    public void TheTriggerWindowOfTheEngines_StaysAsItIs()
        => StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            var windows = new Dictionary<TRVersion.Game, ShownTriggerWindow>();
            var table = new EngineTable();

            ShownTriggerWindow Window(TRVersion.Game engine)
            {
                if (!windows.TryGetValue(engine, out ShownTriggerWindow? window))
                    windows.Add(engine, window = new ShownTriggerWindow(engine));

                return window;
            }

            try
            {
                table.Section("The window");
                table.Ask("the title, and whether plugin and script are shown", engine => Window(engine).Title);
                table.Ask("the width of the trigger type, in columns", engine => System.Windows.Controls.Grid.GetColumnSpan(Window(engine)["paramTriggerType"]));
                table.Ask("the entries of the trigger type", engine => Window(engine).EntriesOf("paramTriggerType"));
                table.AskEach("the entries of the target type, for the type {0}", [TriggerType.Trigger, TriggerType.ConditionNg], (engine, type) => Window(engine).Choose(type, null, null).EntriesOf("paramTargetType"));
                table.Ask("the entries of the plugin", engine => Window(engine).EntriesOf("paramPlugin"));

                table.Section("The fields, the line for the script and the trigger that OK writes");

                foreach (TriggerTargetType targetType in Enum.GetValues<TriggerTargetType>())
                {
                    table.Ask($"every type, with the target type {targetType}",
                        engine => TextChecksum.OfLines(Enum.GetValues<TriggerType>().SelectMany(type => Window(engine).Describe(type, targetType)))[^8..]);
                }

                table.AskEach("{0}", TriggerLevel.Families, (engine, family) => Window(engine).Describe(family, null));
                table.AskEach("a plugin: {0}", TriggerLevel.Families.Where(static family => family.Numbers[0] == 0), (engine, family) => Window(engine).Describe(family, s_plugin));

                foreach (ShownTriggerWindow window in windows.Values)
                    window.ShowNumbers();

                table.AskEach("as numbers: {0}", TriggerLevel.Families.Where(static family => family.Numbers[0] == 50), (engine, family) => Window(engine).Describe(family, null));
            }
            finally
            {
                foreach (ShownTriggerWindow window in windows.Values)
                    window.Dispose();
            }

            table.Verify(CharacterizationPaths.Goldens, "EngineTriggerWindow");
        });

    /// <summary>The trigger window of a level of an engine, shown.</summary>
    private sealed class ShownTriggerWindow : IDisposable
    {
        // A flip effect, an action and a condition that have a list, and a number that none of them has.
        private const ushort SomeNumber = 15;
        private const ushort NumberWithoutFields = 500;

        private static readonly string[] s_fields = ["paramTriggerType", "paramPlugin", "paramTargetType", "paramTarget", "paramTimer", "paramExtra"];

        private readonly TriggerLevel _level;
        private readonly TriggerWindow _view = new();
        private readonly TriggerWindowViewModel _viewModel;
        private readonly Window _window;

        public ShownTriggerWindow(TRVersion.Game engine)
        {
            _level = new TriggerLevel(engine);
            _viewModel = ViewModelOf(new TriggerInstance(new RectangleInt2(1, 1, 1, 1)));
            _view.DataContext = _viewModel;
            _window = new Window { Content = _view, Width = 800, Height = 400, Left = 20, Top = 20, WindowStartupLocation = WindowStartupLocation.Manual };
            _window.Show();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(static () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        public string Title
            => $"{_viewModel.Title}, {(_viewModel.HasPlugins == _viewModel.HasScriptText ? _viewModel.HasPlugins : "one of them")}";

        public TriggerParameterView this[string field]
            => (TriggerParameterView)_view.FindName(field);

        public void ShowNumbers()
            => _viewModel.RawMode = true;

        /// <summary>Sets the fields that the others depend on, in the order in which the window fills them from a trigger.</summary>
        public ShownTriggerWindow Choose(TriggerType type, TriggerTargetType? targetType, ITriggerParameter? plugin)
        {
            this["paramTriggerType"].Parameter = new TriggerParameterUshort((ushort)type);

            if (targetType is { } chosen)
                this["paramTargetType"].Parameter = new TriggerParameterUshort((ushort)chosen);

            this["paramPlugin"].Parameter = plugin;

            return this;
        }

        /// <summary>Gives the checksum of what the window shows and makes for the numbers of a family.</summary>
        public string Describe(TriggerFamily family, ITriggerParameter? plugin)
        {
            _ = Choose(family.Type, family.TargetType, plugin);

            return TextChecksum.OfLines(family.Numbers.SelectMany(number => Describe(family.IsNumberInTarget ? "paramTarget" : "paramTimer", number)))[^8..];
        }

        /// <summary>Describes a type with a target type; where a number decides what the other fields take, for one number.</summary>
        public IEnumerable<string> Describe(TriggerType type, TriggerTargetType targetType)
        {
            _ = Choose(type, targetType, null);

            if (type == TriggerType.ConditionNg || targetType == TriggerTargetType.ActionNg)
                return Describe("paramTimer", SomeNumber);

            return targetType == TriggerTargetType.FlipEffect ? Describe("paramTarget", SomeNumber) : Describe(null);
        }

        // Gives the field that decides what the others take a number, which it keeps when its list has it.
        private IEnumerable<string> Describe(string leading, ushort number)
        {
            var asked = new TriggerParameterUshort(number);
            bool showsNumbers = _viewModel.RawMode;

            _viewModel.RawMode = true;
            this[leading].Parameter = new TriggerParameterUshort(NumberWithoutFields);
            this[leading].Parameter = asked;
            _viewModel.RawMode = showsNumbers;

            // The first entry depends on the platform, and so does everything that depends on it.
            return asked.Equals(this[leading].Parameter) ? [$"{number}: taken", .. Describe(leading)] : [$"{number}: {FallbackOf(leading)}"];
        }

        // Describes the fields as they are, and the script line and the trigger of the first and of the last entries of the lists.
        private List<string> Describe(string? leading)
        {
            var lines = new List<string>();

            lines.AddRange(s_fields.Select(field => $"{field}: {EntriesOf(field)}"));

            foreach (bool last in new[] { false, true })
            {
                foreach (string field in new[] { "paramTarget", "paramTimer", "paramExtra" }.Where(field => field != leading))
                    this[field].Parameter = Pick(field, last);

                lines.AddRange(s_fields.Select(field => $"{field}: {Shown(this[field])}"));
                lines.Add($"{_viewModel.ScriptText} {_viewModel.ScriptEnabled} {_viewModel.CopyAsAnimcommandEnabled} {_viewModel.OneShotEnabled} {_viewModel.OneShot} {_viewModel.Bit1} {_viewModel.Bit2} {_viewModel.Bit3} {_viewModel.Bit4} {_viewModel.Bit5}");
                lines.Add(Confirmed());
            }

            return lines;
        }

        /// <summary>Gives what a field offers: the checksum of the entries of a list with their number and their order, or the control that is there instead.</summary>
        public string EntriesOf(string field)
        {
            TriggerParameterView view = this[field];

            if (List(view).Visibility != Visibility.Visible)
                return Shown(view);

            string[] entries = [.. Items(view).Select(TextOf)];
            string[] sorted = [.. entries.Order(StringComparer.Ordinal)];

            return $"{entries.Length} {OrderOf(view)} {TextChecksum.OfLines(sorted)[^8..]}";
        }

        public void Dispose()
        {
            _window.Close();
            _level.Dispose();
        }

        private TriggerWindowViewModel ViewModelOf(TriggerInstance trigger)
            => new(trigger, _level.Level, new Mock<IDialogService>().Object, new Mock<IMessageService>().Object, new LocalizationService());

        // Presses OK in a window without fields that got the values of this one, so this one stays open. An invalid trigger is asked about first.
        private string Confirmed()
        {
            var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1));
            var type = (TriggerType)(this["paramTriggerType"].Parameter as TriggerParameterUshort)!.Key;
            var targetType = (TriggerTargetType)(this["paramTargetType"].Parameter as TriggerParameterUshort)!.Key;
            ITriggerParameter?[] values = [this["paramPlugin"].Parameter, this["paramTarget"].Parameter, this["paramTimer"].Parameter, this["paramExtra"].Parameter];
            var asked = new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TriggerType = type, TargetType = targetType, Plugin = values[0], Target = values[1], Timer = values[2], Extra = values[3] };

            if (!NgParameterInfo.TriggerIsValid(_level.Level.Settings, asked))
                return "asks before it takes the trigger";

            TriggerWindowViewModel confirmed = ViewModelOf(trigger);

            confirmed.SetCurrentParameters(type, targetType, values[0], values[1], values[2], values[3]);
            confirmed.ConfirmCommand.Execute(null);

            return $"{trigger} | {TextOf(trigger.Plugin)} | {TextOf(trigger.Target)} | {TextOf(trigger.Timer)} | {TextOf(trigger.Extra)} | {trigger.CodeBits} {trigger.OneShot}";
        }

        private ITriggerParameter? Pick(string field, bool last)
        {
            TriggerParameterView view = this[field];

            if (List(view).Visibility == Visibility.Visible)
                return last ? Items(view).MaxBy(TextOf, StringComparer.Ordinal) : Items(view).MinBy(TextOf, StringComparer.Ordinal);

            return Part(view, "numericPart").Visibility == Visibility.Visible ? new TriggerParameterUshort(last ? (ushort)200 : (ushort)2) : view.Parameter;
        }

        private string FallbackOf(string field)
            => Items(this[field]).FirstOrDefault() is { } first && first.Equals(this[field].Parameter) ? "the first entry instead" : TextOf(this[field].Parameter) + " instead";

        // What is on the screen: the selected entry, the number, or the text, and the button that locates the object or resets a value of the wrong kind.
        private static string Shown(TriggerParameterView view)
        {
            var text = (System.Windows.Controls.TextBlock)view.FindName("labelPart");
            var parts = new List<string>();

            if (List(view).Visibility == Visibility.Visible)
                parts.Add("list " + TextOf(List(view).SelectedItem as ITriggerParameter));

            if (view.FindName("numericPart") is NumericUpDown { Visibility: Visibility.Visible } number)
                parts.Add("number " + number.Value.ToString(CultureInfo.InvariantCulture));

            if (text.Visibility == Visibility.Visible)
                parts.Add("text " + text.Text);

            parts.AddRange(new[] { "butViewPart", "butResetPart", "colorPreviewPart" }.Where(part => Part(view, part).Visibility == Visibility.Visible));

            return string.Join(", ", parts);
        }

        private static string OrderOf(TriggerParameterView view)
        {
            ITriggerParameter[] shown = Items(view);
            ITriggerParameter[] sorted = [.. shown];
            string?[] names = [.. sorted.Select(static entry => entry.ToString())];

            if (view.ParameterRange.BuildList(view.Level) is { } entries && entries.SequenceEqual(shown))
                return "in their order";

            Array.Sort(names, sorted);

            return names.SequenceEqual(shown.Select(static entry => entry.ToString())) ? "sorted" : "in another order";
        }

        private static string TextOf(ITriggerParameter? entry) => entry switch
        {
            null => "nothing",
            TriggerParameterUshort number => number.Key.ToString(CultureInfo.InvariantCulture) + "=" + number,
            _ => entry.GetType().Name + " " + entry
        };

        private static ITriggerParameter[] Items(TriggerParameterView view)
            => [.. List(view).Items.Cast<ITriggerParameter>()];

        private static SearchableComboBox List(TriggerParameterView view)
            => (SearchableComboBox)view.FindName("comboPart");

        private static UIElement Part(TriggerParameterView view, string name)
            => (UIElement)view.FindName(name);
    }
}
