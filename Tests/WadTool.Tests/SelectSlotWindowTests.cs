using DarkUI.WPF.CustomControls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Modal;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.SelectSlot;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests;

/// <summary>The search of the window that asks for a slot.</summary>
[TestClass]
[DoNotParallelize]
public class SelectSlotWindowTests
{
    [TestMethod]
    public void TheWindowOpensWithTheKeyboardInTheSearch()
        => StaUiThread.Run(() =>
        {
            CatalogSetup.EnsureLoaded();

            var viewModel = new SelectSlotWindowViewModel(new Wad2 { GameVersion = TRVersion.Game.TR4 }, WadMoveableId.Lara, localizationService: new LocalizationService());
            var view = new SelectSlotWindow { DataContext = viewModel };

            using var window = new InputWindow(view);

            // The dialog host asks the view for its first focus when the window opens.
            Assert.IsTrue(((IModalContent)view).TryFocusInitial());

            Assert.AreSame(view.FindName("searchBox"), Keyboard.FocusedElement);
        });

    [TestMethod]
    public void TheSearchKeepsTheChosenSlot_AndOkTakesIt()
        => StaUiThread.Run(() =>
        {
            CatalogSetup.EnsureLoaded();

            var viewModel = new SelectSlotWindowViewModel(new Wad2 { GameVersion = TRVersion.Game.TR4 }, WadMoveableId.Lara, localizationService: new LocalizationService());
            SlotEntry chosen = viewModel.Slots[2];
            int count = viewModel.Slots.Count;
            var view = new SelectSlotWindow { DataContext = viewModel };

            viewModel.SelectedSlot = chosen;

            using var window = new InputWindow(view);
            var list = (ListBox)view.FindName("slotsList");
            var search = (SearchBox)view.FindName("searchBox");

            search.Text = "lara_";
            Assert.AreEqual(count, list.Items.Count, "The search waits for the end of the typing.");

            search.Text = "no slot has this name";
            Assert.IsTrue(SyntheticKeyEvents.Press(search, Key.Enter));
            Assert.AreEqual(0, list.Items.Count);
            Assert.IsNull(viewModel.DialogResult, "Enter only searches.");
            Assert.AreEqual(chosen.Id, viewModel.ChosenId);

            Assert.IsTrue(SyntheticKeyEvents.Press(search, Key.Escape));
            Assert.AreEqual(count, list.Items.Count);
            Assert.AreEqual(chosen.Id, (list.SelectedItem as SlotEntry)?.Id, "The slot is selected again.");

            search.Text = "no slot has this name";
            search.ApplySearchText();
            viewModel.ConfirmCommand.Execute(null);
            Assert.AreEqual(new WadMoveableId(chosen.Id), viewModel.NewId);
        });
}
