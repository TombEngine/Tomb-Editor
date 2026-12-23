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
using TombLib.NG;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.Dialogs.Trigger;

/// <summary>
/// A search in one list of the trigger window, with the real lists of TRNG: the lists depend on each other, so an entry that is selected only for a moment would throw away the values of the others.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TriggerSearchTests
{
    private static readonly string[] s_fields = ["paramTriggerType", "paramPlugin", "paramTargetType", "paramTarget", "paramTimer", "paramExtra"];

    [TestMethod]
    public void ASearchWithoutAMatchInTheTimerList_KeepsTheExtraOfAnAction()
        => WithWindow(window =>
        {
            window.Choose(TriggerType.Trigger, TriggerTargetType.ActionNg);
            window["paramTimer"].Parameter = new TriggerParameterUshort(15);
            window["paramExtra"].Parameter = new TriggerParameterUshort(20);

            string before = window.State;

            StringAssert.EndsWith(before, "20", "Action 15 allows the extra value 20.");

            SearchableComboBox list = window.List("paramTimer");

            window.Changes.Clear();
            list.IsDropDownOpen = true;
            Settle();
            list.SearchText = "zzzz";
            list.FindNext();
            Settle();
            list.IsDropDownOpen = false;
            Settle();

            Assert.AreEqual(before, window.State);
            CollectionAssert.AreEqual(Array.Empty<string>(), window.Changes);
        });

    [TestMethod]
    [DataRow(TriggerType.Trigger, TriggerTargetType.ActionNg, "paramTimer", 60)]
    [DataRow(TriggerType.ConditionNg, TriggerTargetType.Object, "paramTimer", 60)]
    [DataRow(TriggerType.Trigger, TriggerTargetType.FlipEffect, "paramTarget", 60)]
    public void ASearch_ChangesNoOtherField_ForEveryEntryOfAFamily(TriggerType type, TriggerTargetType targetType, string leading, int atLeast)
        => WithWindow(window =>
        {
            window.Choose(type, targetType);

            ITriggerParameter[] entries = [.. window.List(leading).Items.Cast<ITriggerParameter>()];

            Assert.IsTrue(entries.Length >= atLeast, $"{leading} has the {entries.Length} entries of the catalog.");

            var wrong = new List<string>();

            foreach (ITriggerParameter entry in entries)
            {
                window[leading].Parameter = entry;
                window.ChooseLastEntries(leading);

                string before = window.State;

                foreach (string field in s_fields.Where(window.HasList))
                {
                    SearchableComboBox list = window.List(field);

                    window.Changes.Clear();
                    list.SearchText = "zzzz";
                    list.FindNext();
                    list.ClearFilter(true);

                    if (window.State != before || window.Changes.Count > 0)
                        wrong.Add($"{entry}, search in {field}: {before} became {window.State} by {string.Join("; ", window.Changes)}");

                    if (window.State != before)
                    {
                        window[leading].Parameter = entry;
                        window.ChooseLastEntries(leading);
                    }
                }
            }

            Assert.AreEqual(0, wrong.Count, $"{wrong.Count} searches changed something, first: {string.Join(Environment.NewLine, wrong.Take(5))}");
        });

    [TestMethod]
    [DataRow(TriggerType.Trigger, TriggerTargetType.ActionNg)]
    [DataRow(TriggerType.ConditionNg, TriggerTargetType.Object)]
    public void AMatch_LeavesWhatTheSameEntryPickedByHandLeaves(TriggerType type, TriggerTargetType targetType)
        => WithWindow(window =>
        {
            window.Choose(type, targetType);

            SearchableComboBox list = window.List("paramTimer");
            object[] entries = [.. list.Items.Cast<object>()];
            object start = entries.Last(entry =>
            {
                list.SelectedItem = entry;
                return window.HasList("paramExtra");
            });
            var wrong = new List<string>();

            foreach (object entry in entries.Where(entry => entry != start))
            {
                list.SelectedItem = start;
                window.ChooseLastEntries("paramTimer");

                string before = window.State;

                list.SelectedItem = entry;

                string byHand = window.State;

                list.SelectedItem = start;
                window.ChooseLastEntries("paramTimer");
                Assert.AreEqual(before, window.State);

                window.Changes.Clear();
                list.SearchText = entry.ToString()!;
                list.FindNext();
                list.ClearFilter(true);

                if (window.State != byHand)
                    wrong.Add($"{entry}: {byHand} by hand, {window.State} by the search");

                if (window.Changes.Count(static change => change.StartsWith("paramTimer", StringComparison.Ordinal)) != 1)
                    wrong.Add($"{entry}: {string.Join("; ", window.Changes)}");
            }

            Assert.AreEqual(0, wrong.Count, $"{wrong.Count} matches differ, first: {string.Join(Environment.NewLine, wrong.Take(5))}");
        });

    private static void Settle()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

    private static void WithWindow(Action<ShownTriggerWindow> test)
        => StaUiThread.Run(() =>
        {
            NgCatalogLoader.EnsureLoaded();

            using var rig = SurfaceRig.Create();
            using var window = new ShownTriggerWindow(FixtureLevel.CreateLevel(TRVersion.Game.TRNG).Level);

            test(window);
        });

    /// <summary>The trigger window of a TRNG level, shown, with the values of its six fields.</summary>
    private sealed class ShownTriggerWindow : IDisposable
    {
        private readonly Window _window;
        private readonly TriggerWindow _view = new();

        public ShownTriggerWindow(Level level)
        {
            var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1));

            _view.DataContext = new TriggerWindowViewModel(trigger, level, new Mock<IDialogService>().Object, new Mock<IMessageService>().Object, new LocalizationService());
            _window = new Window { Content = _view, Width = 800, Height = 400, Left = 20, Top = 20, WindowStartupLocation = WindowStartupLocation.Manual };
            _window.Show();
            Settle();

            foreach (string field in s_fields)
                this[field].ParameterChanged += (_, _) => Changes.Add($"{field} = {this[field].Parameter}");
        }

        /// <summary>Gets every change of a field, in order.</summary>
        public List<string> Changes { get; } = [];

        public string State => string.Join(" | ", s_fields.Select(field => this[field].Parameter switch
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

        public void Dispose()
            => _window.Close();
    }
}
