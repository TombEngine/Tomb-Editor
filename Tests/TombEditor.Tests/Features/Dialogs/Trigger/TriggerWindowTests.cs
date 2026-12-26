using System.ComponentModel;
using DarkUI.WPF.CustomControls;
using Moq;
using Nickelony.Toolkit.Dialogs;
using TestSupport;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.NG;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.ViewModels;

namespace TombEditor.Tests.Features.Dialogs.Trigger;

/// <summary>The shown trigger window.</summary>
[TestClass]
[DoNotParallelize]
public class TriggerWindowTests
{
    [TestMethod]
    public void ImportingAScriptLine_ChangesNoObjectBeforeTheWindowIsConfirmed()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var camera = new CameraInstance();

            NgCatalogLoader.EnsureLoaded();
            rig.Editor.Level.Settings.GameVersion = TRVersion.Game.TRNG;
            rig.Handles.Hall.AddObject(rig.Editor.Level, camera);

            var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = TriggerTargetType.Camera, Target = camera };
            string line = $"$2000,{NgCatalog.Instance.FlipEffectTrigger.MainList.Keys.First()},0";
            var dialogs = Mock.Get(ServiceLocator.ResolveService<IDialogService>());

            dialogs.Setup(static service => service.ShowDialogAsync(It.IsAny<INotifyPropertyChanged>(), It.IsAny<IDialogViewModel<bool>>(), It.IsAny<DialogOptions?>()))
                .Callback((INotifyPropertyChanged owner, IDialogViewModel<bool> box, DialogOptions? options) => ((InputBoxWindowViewModel)box).Value = line)
                .ReturnsAsync(true);

            var viewModel = new TriggerWindowViewModel(trigger, rig.Editor.Level);
            int imported = 0;

            viewModel.TriggerImported += _ => imported++;

            using (new ShownView(new TriggerWindow(), viewModel))
            {
                camera.ScriptId = null;
                viewModel.SearchTriggerCommand.Execute(null);
                ShownView.Pump();

                Assert.AreEqual(1, imported, "The line is a trigger.");
                Assert.IsNull(camera.ScriptId);
            }
        });

    [TestMethod]
    public void TheNumberOfAnAnimationRange_StaysWhenItsSetGotAnotherName()
        => ShownTriggerWindow.Run(static window =>
        {
            window.Choose(TriggerType.Trigger, TriggerTargetType.FlipEffect);
            window["paramTarget"].Parameter = new TriggerParameterUshort(56);
            window["paramTimer"].Parameter = new TriggerParameterUshort(1, "2th Animation Range: A name that is gone");

            var timer = (TriggerParameterUshort?)window["paramTimer"].Parameter;

            Assert.AreEqual((ushort)1, timer?.Key);
            Assert.AreEqual(timer, window.List("paramTimer").SelectedItem);
        });

    [TestMethod]
    public void ANumberField_StepsByThePackedByteWithShift()
        => StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var scope = new DialogServiceScope();
            var view = new TriggerParameterView();

            using (new ShownView(view, width: 300.0, height: 100.0))
            {
                var number = (NumericUpDown)view.FindName("numericPart");

                Assert.AreEqual(256.0, number.LargeIncrement);
            }
        });
}
