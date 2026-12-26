using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using TombLib;
using TombLib.LevelData;
using TombLib.NG;

namespace TombEditor.Tests.Features.Dialogs.Trigger;

/// <summary>
/// The fields of the trigger window with the real lists of TRNG: a number that is picked or typed is the number of the trigger.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TriggerWindowFieldsTests
{
    private const int FirstOfTwoLists = 54;
    private const int SecondOfTwoLists = 78;

    /// <summary>The lists of these flipeffects have several parts each, and only the parts differ.</summary>
    [TestMethod]
    public void FromOneFlipeffectToAnother_TheTimerListFollows_AndThePickedNumberStays()
        => ShownTriggerWindow.Run(window =>
        {
            window.Choose(TriggerType.Trigger, TriggerTargetType.FlipEffect);

            foreach ((ushort from, ushort to) in new (ushort, ushort)[] { (FirstOfTwoLists, SecondOfTwoLists), (SecondOfTwoLists, FirstOfTwoLists) })
            {
                window["paramTarget"].Parameter = new TriggerParameterUshort(from);
                window["paramTarget"].Parameter = new TriggerParameterUshort(to);

                CollectionAssert.AreEquivalent(RightList(window, "paramTimer"), KeysOf(window.List("paramTimer")), $"The timers of {to} after {from}.");

                foreach (int index in new[] { 0, window.List("paramTimer").Items.Count / 2, window.List("paramTimer").Items.Count - 1 })
                    AssertPick(window, "paramTimer", index, $"{to} after {from}");
            }
        });

    [TestMethod]
    [DataRow(TriggerTargetType.FlipEffect, "paramTarget", new[] { "paramTimer", "paramExtra" })]
    [DataRow(TriggerTargetType.ActionNg, "paramTimer", new[] { "paramExtra" })]
    public void GoingThroughEveryEntry_EachListIsTheOneOfItsEntry_AndKeepsWhatIsPicked(TriggerTargetType targetType, string leading, string[] dependent)
        => ShownTriggerWindow.Run(window =>
        {
            window.Choose(TriggerType.Trigger, targetType);

            // Those with lists of several parts one after the other, because a list of another kind between them would hide a list that stays.
            var kinds = new List<(ITriggerParameter Entry, string Kinds)>();

            foreach (ITriggerParameter entry in window.List(leading).Items.Cast<ITriggerParameter>().ToArray())
            {
                window[leading].Parameter = entry;
                kinds.Add((entry, string.Join(" ", dependent.Select(field => window[field].ParameterRange.Kind))));
            }

            ITriggerParameter[] entries = [.. kinds.OrderBy(static item => item.Kinds, StringComparer.Ordinal).Select(static item => item.Entry)];
            var wrong = new List<string>();
            int pairs = 0;

            for (int i = 1; i < entries.Length; i++)
            {
                window[leading].Parameter = entries[i - 1];
                window[leading].Parameter = entries[i];

                foreach (string field in dependent.Where(window.HasList))
                {
                    pairs++;

                    if (!RightList(window, field).Order().SequenceEqual(KeysOf(window.List(field)).Order()))
                        wrong.Add($"{field} of {entries[i]} after {entries[i - 1]}");

                    window.List(field).SelectedIndex = window.List(field).Items.Count - 1;

                    if (window.List(field).SelectedItem is not { } picked || !picked.Equals(window[field].Parameter))
                        wrong.Add($"pick in {field} of {entries[i]}");
                }
            }

            Assert.IsTrue(pairs > 20, $"{pairs} lists were compared.");
            Assert.AreEqual(0, wrong.Count, $"{wrong.Count} of {pairs}: {string.Join("; ", wrong.Take(5))}");
        });

    // On some computers an exception under a window takes many milliseconds, and the script line is made anew on every change of a field.
    [TestMethod]
    public void WhileTheFieldsChange_TheScriptLineThrowsNothing()
        => ShownTriggerWindow.Run(window =>
        {
            int thread = Environment.CurrentManagedThreadId;
            int thrown = 0;

            void Count(object? sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
            {
                if (Environment.CurrentManagedThreadId == thread && e.Exception.TargetSite?.Name == nameof(NgParameterInfo.ExportToScriptTrigger))
                    thrown++;
            }

            AppDomain.CurrentDomain.FirstChanceException += Count;

            try
            {
                window.Choose(TriggerType.Trigger, TriggerTargetType.Object);
                window.Choose(TriggerType.Trigger, TriggerTargetType.FlipEffect);

                foreach (ushort number in new ushort[] { FirstOfTwoLists, SecondOfTwoLists })
                    window["paramTarget"].Parameter = new TriggerParameterUshort(number);
            }
            finally
            {
                AppDomain.CurrentDomain.FirstChanceException -= Count;
            }

            Assert.AreEqual(0, thrown);
        });

    [TestMethod]
    public void Escape_AfterANumberWasTyped_ClosesTheWindowAtOnce()
        => ShownTriggerWindow.Run(window =>
        {
            window.Choose(TriggerType.Trigger, TriggerTargetType.Object);
            ShownTriggerWindow.Settle();

            var number = (NumericUpDown)window["paramTimer"].FindName("numericPart");
            TextBox text = number.TextBox!;

            Assert.IsTrue(text.Focus(), "The number takes the focus.");
            text.Text = "12";

            _ = InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, Keyboard.PrimaryDevice.ActiveSource, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            ShownTriggerWindow.Settle();

            Assert.AreEqual(false, window.ViewModel.DialogResult, "One press cancels the window.");
            Assert.AreEqual(0.0, number.Value, "The typed number is gone.");
        });

    private static void AssertPick(ShownTriggerWindow window, string field, int index, string message)
    {
        SearchableComboBox list = window.List(field);
        var entry = (TriggerParameterUshort)list.Items[index]!;

        list.SelectedIndex = index;

        Assert.AreEqual(entry.Key, (window[field].Parameter as TriggerParameterUshort)?.Key, $"{message}: {entry} was picked.");
        Assert.AreEqual(entry, list.SelectedItem, message);
    }

    // The list that the trigger as it stands asks for.
    private static string[] RightList(ShownTriggerWindow window, string field)
    {
        ITriggerParameter? target = window["paramTarget"].Parameter;
        ITriggerParameter? timer = window["paramTimer"].Parameter;
        ITriggerParameter? plugin = window["paramPlugin"].Parameter;
        var targetType = (TriggerTargetType)((TriggerParameterUshort)window["paramTargetType"].Parameter!).Key;

        NgParameterRange range = field == "paramTimer"
            ? NgParameterInfo.GetTimerRange(window.Level.Settings, TriggerType.Trigger, targetType, target, plugin)
            : NgParameterInfo.GetExtraRange(window.Level.Settings, TriggerType.Trigger, targetType, target, timer, plugin, out _);

        return [.. range.BuildList(window.Level).Select(KeyOf)];
    }

    private static string[] KeysOf(SearchableComboBox list)
        => [.. list.Items.Cast<ITriggerParameter>().Select(KeyOf)];

    private static string KeyOf(ITriggerParameter parameter)
        => parameter is TriggerParameterUshort number ? $"{number.Key} {number}" : parameter.ToString() ?? string.Empty;
}
