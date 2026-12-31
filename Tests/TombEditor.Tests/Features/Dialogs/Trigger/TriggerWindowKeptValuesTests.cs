using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.Trigger;

/// <summary>
/// A trigger that a level already has, with a value that the trigger window does not offer for the engine: the window shows it, and OK writes it again. A window that fell back to the first entry of its
/// list would change the trigger of a builder who only wanted to look at it.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TriggerWindowKeptValuesTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, TriggerType.Trigger, TriggerTargetType.FlipMap, 12)]
    [DataRow(TRVersion.Game.TR2, TriggerType.Heavy, TriggerTargetType.FlipOn, 12)]
    [DataRow(TRVersion.Game.TR3, TriggerType.Trigger, TriggerTargetType.FlipOff, 31)]
    [DataRow(TRVersion.Game.TR4, TriggerType.Trigger, TriggerTargetType.FlipMap, 10)]
    [DataRow(TRVersion.Game.TR5, TriggerType.Trigger, TriggerTargetType.Secret, 2)]
    [DataRow(TRVersion.Game.TR5, TriggerType.Heavy, TriggerTargetType.FinishLevel, 3)]
    [DataRow(TRVersion.Game.TR1, TriggerType.Antitrigger, TriggerTargetType.FlipMap, 1)]
    public void OpeningATriggerWithAValueThatIsNotOffered_AndOk_ChangeNothing(TRVersion.Game version, TriggerType type, TriggerTargetType targetType, int target)
    {
        var trigger = new TriggerInstance(new RectangleInt2(1, 1, 1, 1))
        {
            TriggerType = type,
            TargetType = targetType,
            Target = new TriggerParameterUshort((ushort)target),
            Timer = new TriggerParameterUshort(3)
        };

        ShownTriggerWindow.Run(version, trigger, window =>
        {
            Assert.AreEqual($"{(int)type} | 0 | {(int)targetType} | {target} | 3 | -", window.State);

            window.ViewModel.ConfirmCommand.Execute(null);

            Assert.AreEqual(type, trigger.TriggerType);
            Assert.AreEqual(targetType, trigger.TargetType);
            Assert.AreEqual((ushort)target, (trigger.Target as TriggerParameterUshort)?.Key);
        });
    }
}
