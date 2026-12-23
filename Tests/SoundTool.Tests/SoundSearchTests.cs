using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using SoundTool.ViewModels;
using TestSupport;

namespace SoundTool.Tests;

/// <summary>The search filters the list of sounds and changes neither a value nor the selection.</summary>
[TestClass]
[DoNotParallelize]
public class SoundSearchTests
{
    private static readonly string[] s_names = ["LARA_JUMP", "WOLF_HOWL", "LARA_LAND", "BEAR_ROAR"];

    [TestMethod]
    public void Typing_FiltersTheList_AndKeepsTheSelectionTheValuesAndTheTypedNumber()
        => WithWindow((host, window, list, search) =>
        {
            SoundInfoViewModel wolf = host.ViewModel.Sounds[1];

            host.ViewModel.SelectedSound = wolf;
            wolf.Volume = 10;
            Flush();

            NumericUpDown volume = VolumeOf(window);

            Keyboard.Focus(volume.TextBox);
            volume.TextBox!.Text = "50";

            Search(search, "lara");
            CollectionAssert.AreEqual(new[] { "LARA_JUMP", "LARA_LAND" }, Shown(list));
            Assert.AreSame(wolf, host.ViewModel.SelectedSound, "The window still shows the values of the sound that is hidden.");
            Assert.AreEqual(0, list.SelectedItems.Count);

            Search(search, "2");
            CollectionAssert.AreEqual(new[] { "LARA_LAND" }, Shown(list), "The search finds ids too.");

            Search(search, string.Empty);
            CollectionAssert.AreEqual(s_names, Shown(list));
            Assert.AreSame(wolf, host.ViewModel.SelectedSound);
            Assert.AreSame(wolf, list.SelectedItem, "The row is selected again.");

            Assert.IsTrue(host.ViewModel.IsDirty);
            host.ViewModel.CommitInput!();
            Assert.AreEqual(50, wolf.Volume, "The typed number belongs to the sound that it was typed for.");
            Assert.IsTrue(host.ViewModel.Sounds.Where(sound => sound != wolf).All(static sound => sound.Volume != 50));
        });

    [TestMethod]
    public void EnterInTheSearch_SelectsNothing_AndDownGoesToTheFirstMatch()
        => WithWindow((host, _, list, search) =>
        {
            SoundInfoViewModel bear = host.ViewModel.Sounds[3];

            host.ViewModel.SelectedSound = bear;
            Keyboard.Focus(search);
            search.Text = "lara";
            Assert.AreEqual(4, list.Items.Count, "The search waits for the end of the typing.");

            Assert.IsTrue(SyntheticKeyEvents.Press(search, Key.Enter));
            Flush();
            Assert.AreEqual(2, list.Items.Count);
            Assert.AreSame(bear, host.ViewModel.SelectedSound);
            Assert.IsTrue(search.IsKeyboardFocusWithin);

            Assert.IsTrue(SyntheticKeyEvents.Press(search, Key.Down));
            Flush();
            Assert.IsTrue(list.IsKeyboardFocusWithin);
            Assert.AreEqual("LARA_JUMP", host.ViewModel.SelectedSound?.Name, "Down goes to the first match, because the list shows no selected sound.");
        });

    [TestMethod]
    public void SeveralSelectedSounds_AreSelectedAgain_AndDeleteTakesOnlyTheOnesThatAreShown()
        => WithWindow((host, _, list, search) =>
        {
            MainViewModel model = host.ViewModel;
            SoundInfoViewModel[] sounds = [.. model.Sounds];

            model.SelectedSound = sounds[0];
            Flush();
            list.SelectedItems.Add(sounds[1]);
            list.SelectedItems.Add(sounds[2]);
            Assert.AreEqual(3, model.SelectedSounds.Count);

            Search(search, "lara");
            CollectionAssert.AreEquivalent(new[] { sounds[0], sounds[2] }, list.SelectedItems);

            Search(search, "wolf");
            Assert.AreEqual(0, list.SelectedItems.Count);

            Search(search, string.Empty);
            CollectionAssert.AreEquivalent(sounds[..3], list.SelectedItems);
            Assert.AreSame(sounds[0], model.SelectedSound);

            // The hidden wolf stays.
            Search(search, "lara");
            model.DeleteSounds();
            Flush();
            CollectionAssert.AreEqual(new[] { sounds[1], sounds[3] }, model.Sounds.ToArray());
            Assert.AreEqual(string.Empty, model.SearchText, "No sound is left that the search shows, so it ends.");
            Assert.AreEqual(2, list.Items.Count);
        });

    [TestMethod]
    public void Delete_KeepsASoundThatTheSearchHides()
        => WithWindow((host, _, list, search) =>
        {
            MainViewModel model = host.ViewModel;

            model.SelectedSound = model.Sounds[1];
            Flush();
            Search(search, "lara");
            model.DeleteSounds();

            Assert.AreEqual(4, model.Sounds.Count);
            Assert.AreEqual(1, host.Messages.Information.Count);
        });

    [TestMethod]
    public void ASoundThatACommandSelects_IsShown()
        => WithWindow((host, _, list, search) =>
        {
            MainViewModel model = host.ViewModel;

            Search(search, "lara");
            model.CreateSound(9, "NEW");
            Flush();
            Assert.AreEqual(string.Empty, search.Text);
            Assert.AreEqual("NEW", (list.SelectedItem as SoundInfoViewModel)?.Name);

            // A sound that the search shows leaves the search as it is.
            Search(search, "lara");
            model.SelectSound(2);
            Flush();
            Assert.AreEqual("lara", search.Text);
            Assert.AreEqual("LARA_LAND", (list.SelectedItem as SoundInfoViewModel)?.Name);
        });

    [TestMethod]
    public void TheCommandFindNext_SearchesForTheTextThatIsStillTyped()
        => WithWindow((host, _, _, search) =>
        {
            host.ViewModel.SelectedSound = host.ViewModel.Sounds[0];
            search.Text = "lara";
            host.ViewModel.FindNext();
            Assert.AreEqual("LARA_LAND", host.ViewModel.SelectedSound?.Name);
            host.ViewModel.FindNext();
            Assert.AreEqual("LARA_JUMP", host.ViewModel.SelectedSound?.Name);
        });

    private static void WithWindow(Action<SoundToolTestHost, MainWindow, DataGrid, SearchBox> test)
        => StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();

            for (int id = 0; id < s_names.Length; id++)
                host.ViewModel.CreateSound(id, s_names[id]);

            window.Show();
            _ = window.Activate();
            Flush();

            try
            {
                test(host, window, (DataGrid)window.FindName("SoundList"), (SearchBox)window.FindName("SearchField"));
            }
            finally
            {
                window.CloseForUpdate();
            }
        });

    private static void Search(SearchBox search, string text)
    {
        search.Text = text;
        search.ApplySearchText();
        Flush();
    }

    private static string[] Shown(ItemsControl list)
        => [.. list.Items.Cast<SoundInfoViewModel>().Select(static sound => sound.Name)];

    private static NumericUpDown VolumeOf(DependencyObject root)
        => Descendants(root).OfType<NumericUpDown>().Single(static box => box.GetBindingExpression(NumericUpDown.ValueProperty)?.ParentBinding.Path.Path == nameof(SoundInfoViewModel.Volume));

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
        => LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().SelectMany(static child => Descendants(child).Prepend(child));

    private static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
}
