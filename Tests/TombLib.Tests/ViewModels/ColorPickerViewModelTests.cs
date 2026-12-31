using Moq;
using Nickelony.Toolkit.ColorSpaces;
using System.ComponentModel;
using TombLib.WPF.Features.ColorPicker;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Test.ViewModels;

[TestClass]
public class ColorPickerViewModelTests
{
    private static readonly ArgbColor s_red = ArgbColor.FromRgb(255, 0, 0);
    private static readonly ArgbColor s_green = ArgbColor.FromRgb(0, 255, 0);
    private static readonly ArgbColor s_blue = ArgbColor.FromRgb(0, 0, 255);
    private static readonly ArgbColor s_yellow = ArgbColor.FromRgb(255, 255, 0);

    [TestMethod]
    public void SelectingCustomColorsPreservesThePaletteUntilExplicitlySaved()
    {
        var viewModel = new ColorPickerViewModel(ArgbColor.White, [s_red, s_green, s_blue]);

        viewModel.SelectedColor = s_green;

        Assert.AreEqual(1, viewModel.SelectedSlot, "A color that a slot holds selects that slot.");

        viewModel.SelectedColor = s_yellow;

        Assert.AreEqual(1, viewModel.SelectedSlot, "A color that no slot holds keeps the selected slot.");
        Assert.AreEqual(s_green, viewModel.CustomColors.Slots[1]);

        viewModel.SelectedColor = s_blue;

        Assert.AreEqual(2, viewModel.SelectedSlot);
        Assert.AreEqual(s_green, viewModel.CustomColors.Slots[1]);
    }

    [TestMethod]
    public void SavingCustomColorOnlyReplacesTheSelectedSlot()
    {
        var viewModel = new ColorPickerViewModel(ArgbColor.White, [s_red, s_green, s_blue]);

        viewModel.SelectedColor = s_green;
        viewModel.SelectedColor = s_yellow;

        viewModel.SaveCustomCommand.Execute(null);

        CollectionAssert.AreEqual(new ArgbColor?[] { s_red, s_yellow, s_blue }, viewModel.CustomColors.Slots.ToArray());
        Assert.AreEqual(s_yellow, viewModel.SelectedColor);
        Assert.AreEqual(1, viewModel.SelectedSlot);
    }

    [TestMethod]
    public void SavingWithoutASelectedSlot_FillsTheFirstEmptySlot_AndOtherwiseTheFirstSlot()
    {
        var viewModel = new ColorPickerViewModel(ArgbColor.White, [s_red, null, s_blue]);

        viewModel.SelectedColor = s_yellow;
        viewModel.SaveCustomCommand.Execute(null);

        CollectionAssert.AreEqual(new ArgbColor?[] { s_red, s_yellow, s_blue }, viewModel.CustomColors.Slots.ToArray());

        var full = new ColorPickerViewModel(ArgbColor.White, [s_red, s_green]);

        full.SelectedColor = s_yellow;
        full.SaveCustomCommand.Execute(null);

        CollectionAssert.AreEqual(new ArgbColor?[] { s_yellow, s_green }, full.CustomColors.Slots.ToArray());
    }

    [TestMethod]
    public void AColorOfTheCustomPalette_ChangedInThePicker_ReachesTheWorkingCopyOnly()
    {
        var slots = new ArgbColor?[] { s_red, null };
        var viewModel = new ColorPickerViewModel(ArgbColor.White, slots);

        viewModel.CustomColors.SetSlot(1, s_blue);

        Assert.AreEqual(s_blue, viewModel.CustomColors.Slots[1]);
        Assert.IsNull(slots[1], "The slots that the dialog opened with stay as they were.");
        Assert.IsTrue(viewModel.CustomColors.IsEditable);
        CollectionAssert.AreEqual(new[] { viewModel.CustomColors }, viewModel.Palettes.ToArray());
    }

    [TestMethod]
    public void AcceptAndCancel_EndTheDialogWithTheirResult()
    {
        var accepted = new ColorPickerViewModel(ArgbColor.White, []);
        var canceled = new ColorPickerViewModel(ArgbColor.White, []);

        accepted.AcceptCommand.Execute(null);
        canceled.CancelCommand.Execute(null);

        Assert.AreEqual(true, accepted.DialogResult);
        Assert.AreEqual(false, canceled.DialogResult);
    }

    [TestMethod]
    public void TheTextsOfThePickerComeFromTheLocalizationService()
    {
        var localization = new Mock<ILocalizationService>();

        localization.Setup(service => service.WithKeysFor(It.IsAny<INotifyPropertyChanged>())).Returns(localization.Object);
        localization.Setup(service => service[It.IsAny<string>()]).Returns<string>(key => "text:" + key);

        var viewModel = new ColorPickerViewModel(ArgbColor.White, [], localization.Object);

        Assert.AreEqual("text:Accept", viewModel.Labels.Accept);
        Assert.AreEqual("text:Cancel", viewModel.Labels.Cancel);
        Assert.AreEqual("text:Details", viewModel.Labels.Details);
        Assert.AreEqual("text:HueName", viewModel.Labels.HueName);
        Assert.AreEqual("text:CustomColors", viewModel.CustomColors.Name);
    }
}
